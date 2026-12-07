import { ChangeDetectionStrategy, Component, computed, inject, output, signal, viewChild } from '@angular/core';
import { ApiError } from '../core/api/api.service';
import { ConfigService } from '../core/config.service';
import { LazyStyles } from '../core/browser/lazy-styles';
import { ToastService } from '../core/feedback/toast.service';
import { formatDate } from '../core/format';
import { icu } from '../core/i18n/icu';
import { BusyDirective, whileBusy } from '../shared/busy.directive';
import { checkedOf, valueOf } from '../shared/events';
import { SheetComponent } from '../shared/sheet.component';
import { registerDialog } from '../library/dialogs.service';
import { ListingStore } from '../library/listing.store';
import { expiryChoices, ExpiryChoice, lastDate, proposedExpiry, today } from './share-expiry';
import { formOf, formProblem, inputOf, MAX_LABEL, newForm, ShareForm, updateOf } from './share-form';
import { ShareLinkComponent } from './share-link.component';
import { shareName } from './share-status';
import { PublicShareInfo, SharesConfig, ShareAsk, ShareTargetInput } from './share.models';
import { SharesApi } from './shares-api';

/** The space's rules when the configuration has none (an older server): no limit, as the server then checks. */
const NO_RULES: SharesConfig = { on: true, maxDays: 0, requirePassword: false, maxItems: 1000 };

/**
 * Share… (agents/docs/features/public-shares.md): the options of a public link to a file, a folder, chosen items or
 * a search's results (its title, when it stops working, a password, downloads and their limit, the folders inside),
 * checked against the space's rules; then the link to copy, with its QR code. Also changes a link from the lists
 * (`edit`). A sheet on phones.
 */
@Component({
    selector: 'sfe-share-dialog',
    imports: [BusyDirective, SheetComponent, ShareLinkComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    templateUrl: './share.dialog.html',
})
export class ShareDialog {
    private readonly api = inject(SharesApi);
    private readonly config = inject(ConfigService);
    private readonly store = inject(ListingStore);
    private readonly toasts = inject(ToastService);
    private readonly styles = inject(LazyStyles);
    private readonly sheet = viewChild.required<SheetComponent>('sheet');

    /** A link made or changed, for the lists that show it. */
    readonly saved = output<PublicShareInfo>();

    protected readonly ask = signal<ShareAsk | null>(null);
    protected readonly editing = signal<PublicShareInfo | null>(null);
    protected readonly form = signal<ShareForm>(newForm('30'));
    /** The link once made (or given a new address): shown to copy. */
    protected readonly made = signal<PublicShareInfo | null>(null);
    protected readonly error = signal<string | null>(null);
    protected readonly busy = signal(false);
    protected readonly showPassword = signal(false);
    protected readonly maxLabel = MAX_LABEL;
    protected readonly keepPasswordText = $localize`Leave it empty to keep the password`;
    protected readonly cancelTitle = $localize`Close without saving the link (Esc).`;
    protected readonly doneTitle = $localize`Close this window. The link keeps working.`;

    protected readonly rules = computed(() => this.config.config()?.shares ?? NO_RULES);
    protected readonly choices = computed(() => {
        const choices = expiryChoices(this.rules().maxDays);
        return this.editing() ? [{ value: 'keep' as ExpiryChoice, text: this.keepText() }, ...choices] : choices;
    });
    protected readonly firstDate = computed(() => today(new Date()));
    protected readonly lastDate = computed(() => lastDate(this.rules().maxDays, new Date()));
    protected readonly name = computed(() => this.nameOf());
    protected readonly heading = computed(() => this.headingOf());
    protected readonly folders = computed(() => this.hasFolders());
    /** "Guests can only send files" is offered: a new link to one folder. */
    protected readonly canDrop = computed(() => {
        const ask = this.ask();
        return !this.editing() && ask?.kind === 'path' && ask.folder;
    });
    protected readonly problem = computed(() =>
        formProblem(this.form(), {
            rules: this.rules(),
            editing: this.editing(),
            items: this.itemCount(),
            now: new Date(),
        }),
    );

    protected readonly value = valueOf;
    protected readonly checked = checkedOf;

    constructor() {
        registerDialog((dialogs) => dialogs.share, this);
        void this.styles.load('sharing');
    }

    /** Opens the options of a new link to `ask`. */
    async open(ask: ShareAsk): Promise<void> {
        this.reset(ask, null);
        const label = ask.kind === 'query' ? ask.name : '';
        this.form.set(newForm(proposedExpiry(this.rules().maxDays), label, this.rules().maxDropMegabytes));
        await this.show();
    }

    /** Opens the options of a link that exists, to change them. */
    async edit(share: PublicShareInfo): Promise<void> {
        this.reset(null, share);
        this.form.set(formOf(share));
        await this.show();
    }

    protected set<K extends keyof ShareForm>(field: K, value: ShareForm[K]): void {
        this.form.update((form) => ({ ...form, [field]: value }));
        this.error.set(null);
    }

    protected close(): void {
        this.sheet().close();
    }

    protected async save(): Promise<void> {
        if (this.problem() || this.busy()) return;
        const editing = this.editing();
        const share = await whileBusy(this.busy, () => (editing ? this.change(editing) : this.create()));
        if (!share) return;
        // The password isn't kept once the link has it.
        this.form.update((form) => ({ ...form, password: '' }));
        this.saved.emit(share);
        if (editing && !this.form().newAddress) {
            this.toasts.success($localize`Link “${shareName(share)}:name:” changed.`);
            this.close();
        } else {
            this.made.set(share);
            this.sheet().scrollToTop();
        }
    }

    private async create(): Promise<PublicShareInfo | null> {
        const ask = this.ask();
        if (!ask) return null;
        try {
            const share = await this.api.create(targetOf(ask), inputOf(this.form(), new Date()));
            this.store.clearSelection();
            return share;
        } catch (error) {
            this.error.set(reasonOf(error));
            return null;
        }
    }

    private async change(share: PublicShareInfo): Promise<PublicShareInfo | null> {
        try {
            return await this.api.change(share.id, updateOf(this.form(), new Date()));
        } catch (error) {
            this.error.set(reasonOf(error));
            return null;
        }
    }

    private reset(ask: ShareAsk | null, share: PublicShareInfo | null): void {
        this.ask.set(ask);
        this.editing.set(share);
        this.made.set(null);
        this.error.set(null);
        this.showPassword.set(false);
    }

    private async show(): Promise<void> {
        await this.styles.load('sharing');
        this.sheet().open();
        this.sheet().scrollToTop();
    }

    private itemCount(): number {
        const ask = this.ask();
        return ask?.kind === 'items' ? ask.items.length : 1;
    }

    private nameOf(): string {
        const ask = this.ask();
        const editing = this.editing();
        if (editing) return shareName(editing);
        if (!ask) return '';
        if (ask.kind === 'items')
            return icu($localize`{count, plural, one {# item} other {# items}}`, { count: ask.items.length });
        return ask.name;
    }

    private headingOf(): string {
        const ask = this.ask();
        if (this.made()) return $localize`Link ready`;
        if (this.editing()) return $localize`Change the link “${this.name()}:name:”`;
        if (ask?.kind === 'items') return $localize`Share ${this.name()}:items:`;
        if (ask?.kind === 'query') return $localize`Share the results of a search`;
        return $localize`Share “${this.name()}:name:”`;
    }

    /** Whether "Show the folders inside" means something: a folder, or items or results among which may be one. */
    private hasFolders(): boolean {
        const ask = this.ask();
        const editing = this.editing();
        if (editing) return editing.kind !== 'file' && editing.kind !== 'collection';
        if (!ask) return false;
        if (ask.kind === 'path') return ask.folder;
        if (ask.kind === 'collection') return false;
        return ask.kind === 'query' || ask.items.some((item) => item.folder);
    }

    private keepText(): string {
        const expires = this.editing()?.expires;
        return expires ? $localize`As it is now (${formatDate(expires)}:date:)` : $localize`As it is now (never)`;
    }
}

/** What `POST me/shares` gives: one file or folder, the items in their order, or a search's results now. */
export function targetOf(ask: ShareAsk): ShareTargetInput {
    switch (ask.kind) {
        case 'path':
            return { path: ask.path };
        case 'items':
            return { paths: ask.items.map((item) => item.path) };
        case 'query':
            return { query: ask.query, folder: ask.folder };
        case 'collection':
            return { collection: ask.id };
    }
}

/** Why a link wasn't made or changed, as the dialog says it. */
export function reasonOf(error: unknown): string {
    if (error instanceof ApiError && error.type === 'shares-off')
        return $localize`Public links are off in this space, so you can't make or change a link. An administrator \
can turn them on in the space's settings.`;
    if (error instanceof ApiError && error.status === 404)
        return $localize`What you chose to share can't be found any more, or you may no longer share it.`;
    return $localize`Could not save the link: ${(error as Error).message}:reason:`;
}

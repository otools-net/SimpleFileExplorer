import { ChangeDetectionStrategy, Component, computed, inject, input, signal, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ConfigService } from '../core/config.service';
import { copyText } from '../core/copy-path.service';
import { LazyStyles } from '../core/browser/lazy-styles';
import { ToastService } from '../core/feedback/toast.service';
import { checkedOf } from '../shared/events';
import { ShareDialog } from './share.dialog';
import { linkAddress } from './share-link.component';
import { countsText, shareName, shareWhere, shownStatus, statusText } from './share-status';
import { PublicShareInfo } from './share.models';
import { SharesApi } from './shares-api';

/** Whose links a list shows: the account's own (My account), or every link of the space (Administration). */
export type ShareListScope = 'mine' | 'space';

/**
 * A list of public links, newest first, 50 at a time (agents/docs/features/public-shares.md): what each one gives,
 * where it stands, how often it was opened and downloaded. Its owner copies, changes (the share dialog) and ends
 * them; the space's administrators (`shares.manage`) see who made each one and end them. Ended and expired links
 * stay listed until the server removes them, 30 days later.
 */
@Component({
    selector: 'sfe-share-list',
    imports: [RouterLink, ShareDialog],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'share-list' },
    templateUrl: './share-list.component.html',
})
export class ShareListComponent {
    private readonly api = inject(SharesApi);
    private readonly toasts = inject(ToastService);
    protected readonly config = inject(ConfigService);
    private readonly dialog = viewChild<ShareDialog>('dialog');

    readonly scope = input.required<ShareListScope>();

    protected readonly shares = signal<PublicShareInfo[]>([]);
    protected readonly next = signal<number | null>(null);
    protected readonly loading = signal(false);
    protected readonly loaded = signal(false);
    protected readonly error = signal<string | null>(null);
    /** Server administrators: every space's links. */
    protected readonly allSpaces = signal(false);

    /** Public links can work in the space shown: its setting on, and the server in External mode. */
    protected readonly spaceOn = computed(() => this.config.config()?.shares?.on ?? false);
    protected readonly localMode = computed(() => this.config.config()?.mode === 'local');
    protected readonly serverAdmin = computed(() => this.config.user()?.isServerAdmin === true);

    protected readonly installation = { section: 'system', page: 'installation' };
    protected readonly shareSettings = { section: 'access', page: 'shareSettings' };
    protected readonly name = shareName;
    protected readonly where = shareWhere;
    protected readonly counts = countsText;

    constructor() {
        void inject(LazyStyles).load('sharing');
        queueMicrotask(() => void this.load());
    }

    protected status(share: PublicShareInfo): string {
        return statusText(share, this.worksHere(share));
    }

    protected statusClass(share: PublicShareInfo): string {
        return `share-status-${shownStatus(share, this.worksHere(share))}`;
    }

    /** Loads the next page; `restart`: the first page again. */
    protected async load(restart = false): Promise<void> {
        this.loading.set(true);
        try {
            const before = restart ? null : this.next();
            const page =
                this.scope() === 'mine' ? await this.api.mine(before) : await this.api.space(before, this.allSpaces());
            this.shares.update((shown) => (restart ? page.shares : [...shown, ...page.shares]));
            this.next.set(page.next);
            this.error.set(null);
        } catch (error) {
            this.error.set((error as Error).message);
        } finally {
            this.loading.set(false);
            this.loaded.set(true);
        }
    }

    protected everySpace(event: Event): void {
        this.allSpaces.set(checkedOf(event));
        this.next.set(null);
        void this.load(true);
    }

    protected async copy(share: PublicShareInfo): Promise<void> {
        if (!share.link) return;
        try {
            await copyText(linkAddress(share.link));
            this.toasts.show($localize`Link copied.`);
        } catch {
            this.toasts.error($localize`Could not copy the link.`);
        }
    }

    protected change(share: PublicShareInfo): void {
        void this.dialog()?.edit(share);
    }

    /** A link changed in the dialog: shown with its new values. */
    protected replace(changed: PublicShareInfo): void {
        this.shares.update((shown) => shown.map((share) => (share.id === changed.id ? changed : share)));
    }

    protected async end(share: PublicShareInfo): Promise<void> {
        const name = shareName(share);
        const question = $localize`End the link “${name}:name:”? People who open it will see that there is nothing \
to show. This cannot be undone.`;
        if (!confirm(question)) return;
        try {
            if (this.scope() === 'mine') await this.api.end(share.id);
            else await this.api.endInSpace(share.id);
            this.toasts.success($localize`Link “${name}:name:” ended.`);
            const ended = new Date().toISOString();
            this.replace({ ...share, status: 'ended', endReason: 'revoked', ended, link: null });
        } catch (error) {
            this.toasts.error($localize`Could not end the link “${name}:name:”: ${(error as Error).message}:reason:`);
        }
    }

    /** The space's switch applies to its own links; the configuration tells nothing of other spaces. */
    private worksHere(share: PublicShareInfo): boolean {
        return share.tenantId !== this.config.tenant()?.id || this.spaceOn();
    }
}

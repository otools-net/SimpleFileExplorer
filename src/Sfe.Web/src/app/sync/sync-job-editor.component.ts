import { ChangeDetectionStrategy, Component, computed, inject, output, signal, viewChild } from '@angular/core';
import { fieldErrors } from '../access/access-parts';
import { Api } from '../core/api/api.service';
import { SyncJobInput, SyncJobView, SyncMode, SyncPlace } from '../core/models/sync.models';
import { UsableConnections } from '../core/usable-connections';
import { FolderBrowser, folderBrowser, FolderBrowserComponent } from '../files/folder-browser.component';
import { checkedOf, valueOf } from '../shared/events';
import { SheetComponent } from '../shared/sheet.component';
import { limitOf, MODE_HINTS, MODE_NAMES, patternsOf, placeText } from './sync-texts';

/** The fields of the form, under which the server's refusals show; the others show below it. */
const FORM_FIELDS = [
    'name',
    'source.path',
    'target.path',
    'exclusions',
    'deleteLimitPercent',
    'deleteLimitCount',
    'forGoodAllowed',
];

type Side = 'source' | 'target';

/**
 * A sync job made or changed, in a sheet: its name, the folder copied (any place the session reads) and the one it is
 * copied into (any place it writes to), picked by clicking through them; the mode, the patterns left out, a mirror's
 * limits, and the tick a target without a trash needs. The server checks it all and says what is wrong per field.
 */
@Component({
    selector: 'sfe-sync-job-editor',
    imports: [FolderBrowserComponent, SheetComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    templateUrl: './sync-job-editor.component.html',
})
export class SyncJobEditorComponent {
    private readonly api = inject(Api);
    private readonly connections = inject(UsableConnections);

    protected readonly sheet = viewChild.required<SheetComponent>('sheet');

    readonly saved = output<SyncJobView>();

    protected readonly id = signal<number | null>(null);
    protected readonly name = signal('');
    protected readonly mode = signal<SyncMode>('copy');
    protected readonly exclusions = signal('');
    protected readonly percent = signal('');
    protected readonly count = signal('');
    protected readonly forGood = signal(false);
    /** The side whose folder picker is open; null: both closed. */
    protected readonly picking = signal<Side | null>(null);
    protected readonly errors = signal<Record<string, string>>({});
    protected readonly problem = signal<string | null>(null);
    protected readonly saving = signal(false);

    /**
     * The job's folders as saved, by side, until that side's picker is opened: a folder that can't be listed now (gone,
     * a connection to sign in to again) stays the job's, instead of the root its picker falls back to.
     */
    private readonly kept = signal<Partial<Record<Side, SyncPlace>>>({});

    protected readonly source = folderBrowser();
    protected readonly target = folderBrowser();
    protected readonly sides: Side[] = ['source', 'target'];
    protected readonly modes: SyncMode[] = ['copy', 'mirror'];
    protected readonly modeNames = MODE_NAMES;
    protected readonly modeHints = MODE_HINTS;
    protected readonly valueOf = valueOf;
    protected readonly checkedOf = checkedOf;

    protected readonly heading = computed(() =>
        this.id() === null ? $localize`New sync job` : $localize`Change the sync job`,
    );

    /** Opens the sheet on `job`, or on a new job (the library's root copied, nothing chosen as the target). */
    async open(job: SyncJobView | null = null): Promise<void> {
        this.id.set(job?.id ?? null);
        this.name.set(job?.name ?? '');
        this.mode.set(job?.mode ?? 'copy');
        this.exclusions.set(job?.exclusions.join('\n') ?? '');
        this.percent.set(job?.deleteLimitPercent?.toString() ?? '');
        this.count.set(job?.deleteLimitCount?.toString() ?? '');
        this.forGood.set(job?.forGoodAllowed ?? false);
        this.errors.set({});
        this.problem.set(null);
        this.picking.set(job ? null : 'source');
        this.kept.set(job ? { source: job.source, target: job.target } : {});
        this.sheet().open();
        const usable = (await this.connections.load(true)).filter((c) => c.state !== 'needsReconnecting');
        this.source.places.set(usable.length ? usable : null);
        this.target.offer(usable);
        if (!this.target.places()?.length) this.target.places.set(null);
        void this.place(this.source, job?.source);
        void this.place(this.target, job?.target);
    }

    /** The folder chosen on a side, said with its place; none while the places are shown. */
    protected chosen(side: Side): string {
        const browser = this.browser(side);
        const kept = this.kept()[side];
        if (kept) return placeText(browser.nameOf(kept.connection), kept.path);
        if (browser.top()) return $localize`:no folder chosen:None yet`;
        return placeText(browser.placeName(), browser.target());
    }

    protected toggle(side: Side): void {
        this.picking.update((open) => (open === side ? null : side));
        this.kept.update((kept) => ({ ...kept, [side]: undefined }));
    }

    protected browser(side: Side): FolderBrowser {
        return side === 'source' ? this.source : this.target;
    }

    protected async save(event?: Event): Promise<void> {
        event?.preventDefault();
        if (this.saving() || !this.name().trim()) return;
        this.saving.set(true);
        this.errors.set({});
        this.problem.set(null);
        try {
            const job = await this.api.saveSyncJob(this.id(), this.input());
            this.saved.emit(job);
            this.sheet().close();
        } catch (error) {
            this.showError(error);
        } finally {
            this.saving.set(false);
        }
    }

    /** The target is a connection: a run may need to replace and delete there for good. */
    protected targetIsConnection(): boolean {
        return (this.kept().target?.connection ?? this.target.connection()) !== null;
    }

    private input(): SyncJobInput {
        const mirror = this.mode() === 'mirror';
        return {
            name: this.name().trim(),
            source: this.placeOf('source'),
            target: this.placeOf('target'),
            mode: this.mode(),
            forGoodAllowed: this.targetIsConnection() && this.forGood(),
            exclusions: patternsOf(this.exclusions()),
            deleteLimitPercent: mirror ? limitOf(this.percent()) : null,
            deleteLimitCount: mirror ? limitOf(this.count()) : null,
        };
    }

    /** The side's folder: the job's while its picker stayed closed; with the places shown, none (the server tells). */
    private placeOf(side: Side): SyncPlace {
        const kept = this.kept()[side];
        if (kept) return kept;
        const browser = this.browser(side);
        return browser.top()
            ? { connection: null, path: null }
            : { connection: browser.connection(), path: browser.target() };
    }

    /** Shows a side at the job's folder, or at its top level (the library alone: its root). */
    private place(browser: FolderBrowser, place: SyncPlace | undefined): Promise<void> {
        if (place) return browser.browse(place.path ?? '', place.connection);
        if (browser.places()) {
            browser.showTop();
            return Promise.resolve();
        }
        return browser.browse('', null);
    }

    /** The server's refusals under their fields (the pickers opened on theirs), the others below the form. */
    private showError(error: unknown): void {
        const fields = fieldErrors(error);
        if (!fields) {
            this.problem.set((error as Error).message);
            return;
        }
        this.errors.set(fields);
        if (fields['source.path']) this.picking.set('source');
        else if (fields['target.path']) this.picking.set('target');
        const others = Object.entries(fields).filter(([key]) => !FORM_FIELDS.includes(key));
        if (others.length) this.problem.set(others.map(([, message]) => message).join(' '));
    }
}

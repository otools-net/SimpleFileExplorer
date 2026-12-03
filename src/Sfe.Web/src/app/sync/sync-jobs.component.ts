import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, signal, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Api } from '../core/api/api.service';
import { ConfigService } from '../core/config.service';
import { formatDate } from '../core/format';
import { SyncJobView, SyncPlace } from '../core/models/sync.models';
import { ToastService } from '../core/feedback/toast.service';
import { UsableConnections } from '../core/usable-connections';
import { visibleInterval } from '../core/browser/visible-interval';
import { IconComponent } from '../shared/icon.component';
import { ScheduleDraft, ScheduleFormComponent } from '../tasks/schedule-form.component';
import { SyncDryRunComponent } from './sync-dry-run.component';
import { SyncJobEditorComponent } from './sync-job-editor.component';
import { deletesHeld, MODE_NAMES, placeText, runText } from './sync-texts';

/** How often the list is read again while a job runs. */
const REFRESH_MS = 2000;

/** How a run is started: a real one, a dry run, or a mirror's deletes let past the job's limits. */
type RunKind = 'run' | 'dryRun' | 'allowDeletes';

/**
 * Background tasks › Sync jobs: the space's saved sync jobs (agents/docs/features/sync-jobs.md), each with its folders,
 * mode and last result, or its run going on; new, change, run, dry run (and its list), schedule, cancel, delete.
 * Read again while a run goes on.
 */
@Component({
    selector: 'sfe-sync-jobs',
    imports: [IconComponent, RouterLink, ScheduleFormComponent, SyncDryRunComponent, SyncJobEditorComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'sync-page' },
    templateUrl: './sync-jobs.component.html',
})
export class SyncJobsComponent {
    private readonly api = inject(Api);
    private readonly config = inject(ConfigService);
    private readonly connections = inject(UsableConnections);
    private readonly toasts = inject(ToastService);

    protected readonly editor = viewChild.required(SyncJobEditorComponent);
    protected readonly dryRun = viewChild.required(SyncDryRunComponent);

    protected readonly jobs = signal<SyncJobView[]>([]);
    protected readonly loaded = signal(false);
    protected readonly error = signal<string | null>(null);
    protected readonly modeNames = MODE_NAMES;
    /** The new schedule being filled in, under its job. */
    protected readonly scheduling = signal<ScheduleDraft | null>(null);

    protected readonly running = computed(() => this.jobs().some((job) => job.run !== null));

    constructor() {
        void this.connections.load();
        void this.load();
        const stop = visibleInterval(() => {
            if (this.running()) void this.load();
        }, REFRESH_MS);
        inject(DestroyRef).onDestroy(stop);
    }

    protected async load(): Promise<void> {
        try {
            const jobs = await this.api.syncJobs();
            this.ended(jobs);
            this.jobs.set(jobs);
            this.error.set(null);
        } catch (error) {
            this.error.set($localize`Could not load the sync jobs: ${(error as Error).message}:reason:`);
        } finally {
            this.loaded.set(true);
        }
    }

    protected place(place: SyncPlace): string {
        const name = place.connection === null ? this.config.libraryName() : this.connections.name(place.connection);
        return placeText(name, place.path);
    }

    protected progress(job: SyncJobView): string {
        return job.run ? runText(job.run) : '';
    }

    protected lastRun(job: SyncJobView): string {
        return job.lastRun ? $localize`Last run ${formatDate(job.lastRun)}:date:` : $localize`Never run`;
    }

    protected deletesHeld(job: SyncJobView): boolean {
        return deletesHeld(job);
    }

    protected nextRun(job: SyncJobView): string {
        return job.nextRun
            ? $localize`Next run ${formatDate(job.nextRun)}:date:`
            : $localize`Its schedules won't run it again`;
    }

    protected schedule(job: SyncJobView): void {
        this.scheduling.set({ task: 'sync', job: { id: job.id, name: job.name } });
    }

    protected async scheduled(): Promise<void> {
        const name = this.scheduling()?.job?.name ?? '';
        this.scheduling.set(null);
        this.toasts.success($localize`Schedule of “${name}:job:” saved.`);
        await this.load();
    }

    protected async run(job: SyncJobView, kind: RunKind = 'run'): Promise<void> {
        const name = job.name;
        if (kind === 'allowDeletes') {
            const question = $localize`Run “${name}:job:” and delete at the target what the source no longer has, \
even past the job's limits? The files go to the target's trash, when it has one.`;
            if (!confirm(question)) return;
        }
        try {
            const started = await this.api.runSyncJob(job.id, {
                dryRun: kind === 'dryRun' || undefined,
                allowDeletes: kind === 'allowDeletes' || undefined,
            });
            this.jobs.update((jobs) => jobs.map((one) => (one.id === job.id ? started : one)));
        } catch (error) {
            this.toasts.error($localize`Could not start “${name}:job:”: ${(error as Error).message}:reason:`);
        }
    }

    protected async cancel(job: SyncJobView): Promise<void> {
        try {
            await this.api.cancelSyncJob(job.id);
        } catch (error) {
            this.toasts.error($localize`Could not stop “${job.name}:job:”: ${(error as Error).message}:reason:`);
        }
        await this.load();
    }

    protected async remove(job: SyncJobView): Promise<void> {
        const name = job.name;
        const question = $localize`Delete the sync job “${name}:job:”? The files it copied stay where they are.`;
        if (!confirm(question)) return;
        try {
            await this.api.deleteSyncJob(job.id);
            this.toasts.show($localize`Sync job “${name}:job:” deleted.`);
        } catch (error) {
            this.toasts.error($localize`Could not delete “${name}:job:”: ${(error as Error).message}:reason:`);
        }
        await this.load();
    }

    /** A dry run that ended since the last read opens its list. */
    private ended(jobs: SyncJobView[]): void {
        for (const before of this.jobs()) {
            const now = jobs.find((job) => job.id === before.id);
            if (before.run?.dryRun && now && !now.run) void this.dryRun().open(now);
        }
    }
}

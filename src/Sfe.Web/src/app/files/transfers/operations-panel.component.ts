import {
    ChangeDetectionStrategy,
    Component,
    DestroyRef,
    effect,
    ElementRef,
    inject,
    OnInit,
    signal,
} from '@angular/core';
import { ClashSide } from '../../core/models/models';
import { ConflictChoice, FileJobView } from '../file.models';
import { baseName } from '../../core/paths';
import { checkedOf } from '../../shared/events';
import { IconComponent } from '../../shared/icon.component';
import { FolderMenu } from '../../library/folder-menu';
import { ContextMenuDirective, MenuEntry, MenuTarget } from '../../menus/context-menu';
import { ListingStore } from '../../library/listing.store';
import { FileTransfers, finished, pasteTitle } from './file-transfers';
import { UploadsPanelComponent } from '../uploads/uploads-panel.component';
import { UploadQueue } from '../uploads/uploads';
import { ItemDrops } from '../commands/item-drops';
import { canRetryTransfer, jobPlaces, PlaceTransfers } from './place-transfers';
import { Api } from '../../core/api/api.service';
import { joinParts } from '../../core/format';
import { JobActivity, JobPace } from './job-activity';
import {
    clashSide,
    clipboardText,
    compressTitle,
    destination,
    extractTitle,
    jobStatus,
    speedText,
    stalledText,
    timeLeft,
    transferTitle,
    whereOf,
} from './operations-texts';

/**
 * The moves and copies of the session, at the bottom of the page while they run and until closed: progress, Cancel,
 * the question of a name clash (with "for the rest"), then what was done and what was not. It also listens to the
 * page's drags: listed items dropped onto folders, files dropped from the computer (`ItemDrops`).
 */
@Component({
    selector: 'sfe-operations-panel',
    imports: [IconComponent, UploadsPanelComponent, ContextMenuDirective],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: {
        class: 'operations-panel',
        role: 'region',
        '[attr.aria-label]': 'label',
        '[hidden]': '!transfers.jobs().length && !transfers.clipboard() && !uploads.batches().length',
        '(document:dragstart)': 'drops.start($event)',
        '(document:dragover)': 'drops.over($event)',
        '(document:dragleave)': 'drops.leave($event)',
        '(document:drop)': 'drops.drop($event)',
        '(document:dragend)': 'drops.end()',
    },
    templateUrl: './operations-panel.component.html',
})
export class OperationsPanelComponent implements OnInit {
    protected readonly transfers = inject(FileTransfers);
    protected readonly uploads = inject(UploadQueue);
    private readonly store = inject(ListingStore);
    private readonly folders = inject(FolderMenu);
    private readonly places = inject(PlaceTransfers);
    private readonly api = inject(Api);

    protected readonly label = $localize`Operations and uploads`;
    protected readonly forAll = signal(false);
    protected readonly baseName = baseName;
    protected readonly pasteTitle = pasteTitle;
    protected readonly closeLabel = $localize`Close`;
    protected readonly closeHint = $localize`Take it off the list.`;
    protected readonly cancelHint = $localize`Stop it. What is already done stays.`;
    protected readonly canRetry = canRetryTransfer;
    /** Each job's bytes between two looks: its speed, and whether they still arrive. */
    private readonly activity = new JobActivity();
    protected readonly drops = new ItemDrops();

    constructor() {
        // Toasts show above the panel (styles/toasts.css): how far its top is from the window's bottom, 0 while hidden.
        if (typeof ResizeObserver === 'undefined') return;
        const host = inject(ElementRef<HTMLElement>).nativeElement;
        const root = document.documentElement.style;
        const place = () => {
            const rect = host.getBoundingClientRect();
            root.setProperty(
                '--operations-clearance',
                `${rect.height > 0 ? Math.max(0, Math.round(window.innerHeight - rect.top)) : 0}px`,
            );
        };
        const observer = new ResizeObserver(place);
        observer.observe(host);
        window.addEventListener('resize', place);
        // The selection bar lifts the panel without resizing it.
        effect(() => {
            this.store.selection();
            requestAnimationFrame(place);
        });
        inject(DestroyRef).onDestroy(() => {
            observer.disconnect();
            window.removeEventListener('resize', place);
            root.removeProperty('--operations-clearance');
        });
    }

    ngOnInit(): void {
        this.transfers.resume();
        void this.uploads.resume();
    }

    protected clipboardText(): string {
        const clipboard = this.transfers.clipboard();
        return clipboard ? clipboardText(clipboard) : '';
    }

    protected paste(): void {
        this.transfers.paste(this.store.route().path);
    }

    /** A job's menu (a right click): its button (Cancel, or Close once done), then the folder it puts things into. */
    protected jobMenu(job: FileJobView): MenuTarget {
        return {
            kind: 'job',
            key: `job:${job.id}`,
            name: this.title(job),
            entries: () => {
                const entries: MenuEntry[] = this.isDone(job)
                    ? [
                          {
                              id: 'close',
                              label: this.closeLabel,
                              icon: 'close',
                              title: this.closeHint,
                              run: () => this.transfers.dismiss(job),
                          },
                      ]
                    : [
                          {
                              id: 'cancel',
                              label: $localize`Cancel`,
                              icon: 'close',
                              title: this.cancelHint,
                              run: () => void this.transfers.cancel(job),
                          },
                      ];
                return [...entries, ...this.folders.targetEntries(job.target)];
            },
        };
    }

    protected isDone(job: FileJobView): boolean {
        return finished(job);
    }

    protected title(job: FileJobView): string {
        const where = whereOf(job.target, this.places.nameOf(jobPlaces(job).to));
        if (job.kind === 'compress') return compressTitle(job, where);
        if (job.kind === 'extract') return extractTitle(job, where);
        return transferTitle(job, destination(where, this.places.journey(job)));
    }

    protected progressMax(job: FileJobView): number {
        return byBytes(job) ? job.bytesTotal : Math.max(1, job.total);
    }

    protected progressValue(job: FileJobView): number {
        return byBytes(job) ? job.bytesDone : job.done;
    }

    /** Whether the job's bytes arrive now, or none came for a while (the bar's stripes, the waiting line). */
    protected pace(job: FileJobView): JobPace {
        const now = Date.now();
        this.activity.see(job, now);
        return this.activity.pace(job, now);
    }

    protected status(job: FileJobView): string {
        const now = Date.now();
        if (this.activity.pace(job, now) === 'stalled' && (job.kind === 'copy' || job.kind === 'move'))
            return joinParts([jobStatus(job, null), stalledText(job.kind, this.activity.quietSeconds(job, now))]);
        return jobStatus(job, this.left(job, now));
    }

    protected side(side: ClashSide): string {
        return clashSide(side);
    }

    /** What was not done, skipped included; an extraction's result whatever it is (what it left out). */
    protected problems(job: FileJobView) {
        return job.results.filter(
            (result) =>
                result.status !== 'done' || ((job.kind === 'extract' || job.kind === 'compress') && result.message),
        );
    }

    /** Runs a transfer's failed items again, following the job answered (a new one takes the old one's place). */
    protected async retry(job: FileJobView): Promise<void> {
        const view = await this.transfers.follow(() => this.api.retryFileJob(job.id), 'retry');
        if (view && view.id !== job.id) this.transfers.dismiss(job);
    }

    protected answer(job: FileJobView, choice: Exclude<ConflictChoice, 'ask'>): void {
        void this.transfers.answer(job, choice, this.forAll());
        this.forAll.set(false);
    }

    protected checked(event: Event): boolean {
        return checkedOf(event);
    }

    /**
     * The speed and the time left of a job measured in bytes, from when its bytes started moving (a queue's wait left
     * out); null before they move.
     */
    private left(job: FileJobView, now: number): string | null {
        const start = this.activity.start(job);
        if (job.state !== 'running' || !start) return null;
        const speed = this.activity.speed(job, now);
        return (
            joinParts([speed ? speedText(speed) : null, timeLeft(start, now, job.bytesDone, job.bytesTotal)]) || null
        );
    }
}

/**
 * The bar counts bytes when the job has a byte total. A move of several items counts them instead: its total grows as
 * each item starts copying (to another drive, between places), so a bar in bytes would go back.
 */
function byBytes(job: FileJobView): boolean {
    return Boolean(job.bytesTotal) && (job.kind !== 'move' || job.total === 1);
}

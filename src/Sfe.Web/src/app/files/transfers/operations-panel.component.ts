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
import {
    clashSide,
    clipboardText,
    compressTitle,
    destination,
    extractTitle,
    jobStatus,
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
    /** When each job's bytes were first seen moving, and how many then: its speed since. */
    private readonly moving = new Map<number, { at: number; bytes: number }>();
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
        return job.kind !== 'move' && job.bytesTotal ? job.bytesTotal : Math.max(1, job.total);
    }

    protected progressValue(job: FileJobView): number {
        return job.kind !== 'move' && job.bytesTotal ? job.bytesDone : job.done;
    }

    protected status(job: FileJobView): string {
        return jobStatus(job, job.kind === 'extract' || job.kind === 'compress' ? this.left(job) : null);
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

    /** The time left of a job measured in bytes, from when its bytes started moving (a queue's wait left out). */
    private left(job: FileJobView): string | null {
        if (job.state !== 'running' || !job.bytesDone) return null;
        let start = this.moving.get(job.id);
        if (!start) this.moving.set(job.id, (start = { at: Date.now(), bytes: job.bytesDone }));
        return timeLeft(start, Date.now(), job.bytesDone, job.bytesTotal);
    }
}

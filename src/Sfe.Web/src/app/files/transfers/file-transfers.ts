import { computed, DestroyRef, inject, Injectable, signal } from '@angular/core';
import { Api } from '../../core/api/api.service';
import { ConfigService } from '../../core/config.service';
import { LibraryItem } from '../../core/models/models';
import {
    CompressRequest,
    ConflictChoice,
    ExtractRequest,
    FileJobKind,
    FileJobRequest,
    FileJobView,
} from '../file.models';
import { baseName, parentPath } from '../../core/paths';
import { Rights } from '../../core/rights';
import { ToastService } from '../../core/feedback/toast.service';
import { isExtractable } from '../../formats/formats';
import { Dialogs } from '../../library/dialogs.service';
import { currentPosition } from '../../library/items/listing-position';
import { folderLink } from '../../library/library-route';
import { ListingStore } from '../../library/listing.store';
import { FileClipboard } from '../commands/file-clipboard';
import { jobPlaces, PlaceTransfers } from './place-transfers';
import { itemCount } from '../file-dialog-texts';
import { TransferUndo } from './transfer-undo';
import { ArchiveJobToasts } from '../archives/archive-job-toasts';
import {
    couldNotStart,
    keptToast,
    notDoneToast,
    openHint,
    stoppedToast,
    transferredToast,
    whereOf,
} from './operations-texts';

/** How often (ms) running jobs are asked for. */
const POLL = 700;

export { type FileClipboard, pasteTitle } from '../commands/file-clipboard';

/**
 * Moves and copies (agents/docs/features/move-and-copy.md): starts them on the server, where each is a job running in
 * the background, follows those of the session for the operations panel, answers their questions and updates the
 * listing when they end. The clipboard of Ctrl+X, Ctrl+C and Ctrl+V lives here too.
 */
@Injectable({ providedIn: 'root' })
export class FileTransfers {
    private readonly api = inject(Api);
    private readonly config = inject(ConfigService);
    private readonly store = inject(ListingStore);
    private readonly toasts = inject(ToastService);
    private readonly dialogs = inject(Dialogs);
    private readonly places = inject(PlaceTransfers);

    /** Extractions this page started, by job: one failing on its password is asked again (never the password). */
    private readonly extractions = new Map<number, ExtractRequest>();
    private readonly undo = new TransferUndo((paths, origin, places) => this.transfer('move', paths, origin, places));
    private readonly archiveToasts = new ArchiveJobToasts({
        can: (job) => this.canRetryExtraction(job),
        run: (job) => this.retryExtraction(job),
    });

    /** The session's jobs shown in the operations panel, newest first. */
    readonly jobs = signal<FileJobView[]>([]);
    readonly clipboard = signal<FileClipboard | null>(null);

    /** Jobs closed in the panel. */
    private readonly dismissed = new Set<number>();
    /** Jobs this tab started: their end may be undone here. */
    private readonly startedHere = new Set<number>();
    /** Jobs seen running: their end updates the listing once. */
    private readonly following = new Set<number>();
    private timer: ReturnType<typeof setTimeout> | undefined;

    /** The paths cut (Ctrl+X), shown faded until pasted. */
    readonly cutPaths = computed<ReadonlySet<string>>(() => {
        const clipboard = this.clipboard();
        return new Set(clipboard?.kind === 'move' ? clipboard.items.map((item) => item.path) : []);
    });

    constructor() {
        inject(DestroyRef).onDestroy(() => clearTimeout(this.timer));
    }

    /** Follows the session's jobs still running (started before the page was loaded). */
    resume(): void {
        if (
            [Rights.moveFiles, Rights.copyFiles, Rights.extractFiles, Rights.compressFiles].some((right) =>
                this.config.can(right),
            )
        )
            this.poll(0);
    }

    canMove(item: LibraryItem): boolean {
        return this.may(Rights.moveFiles, item);
    }

    /** Copies only open what they copy: a read-only folder's files can be copied elsewhere. */
    canCopy(item: LibraryItem): boolean {
        return this.config.can(Rights.copyFiles) && this.store.can(Rights.viewFiles, item);
    }

    /**
     * May extract the archive `item` somewhere: its content is opened (view, download) and written where one may
     * extract (checked when the folder is picked, and by the server).
     */
    canExtract(item: LibraryItem): boolean {
        return (
            isExtractable(item) &&
            this.config.can(Rights.extractFiles) &&
            this.store.can(Rights.viewFiles, item) &&
            this.store.can(Rights.download, item)
        );
    }

    /** May extract `item` beside it, in the folder listed (not in search results, whose folders differ). */
    canExtractBeside(item: LibraryItem): boolean {
        return (
            this.canExtract(item) &&
            !this.store.searching() &&
            this.store.can(Rights.extractFiles) &&
            !this.store.folderAccess()?.pathOnly
        );
    }

    /**
     * May put `item` in a zip: it is read (view, download); the zip goes where one may compress (the folder listed).
     */
    canCompress(item: LibraryItem): boolean {
        return (
            this.config.can(Rights.compressFiles) &&
            this.store.can(Rights.viewFiles, item) &&
            this.store.can(Rights.download, item)
        );
    }

    /** The folder a zip of `items` goes into: the one listed, or in search results the first item's. */
    compressTarget(items: LibraryItem[]): string {
        return this.store.searching() ? parentPath(items[0]?.path ?? '') : this.store.route().path;
    }

    /** Starts a compression and follows it. */
    compress(request: CompressRequest): Promise<FileJobView | null> {
        return this.follow(() => this.api.startCompress(request), 'compress');
    }

    /** Starts an extraction and follows it. */
    async extract(request: ExtractRequest): Promise<FileJobView | null> {
        const view = await this.follow(() => this.api.startExtract(request), 'extract');
        if (view) this.extractions.set(view.id, { ...request, password: null });
        return view;
    }

    /** The extraction `job` failed on its password, and this page started it: it can be asked again with one. */
    canRetryExtraction(job: FileJobView): boolean {
        return (
            job.kind === 'extract' &&
            job.results[0]?.status === 'needsPassword' &&
            this.extractions.has(job.id) &&
            Boolean(this.dialogs.extract())
        );
    }

    /** Extract… again, as `job` was asked (archive, entries chosen, folder, new folder or not), for its password. */
    retryExtraction(job: FileJobView): void {
        const request = this.extractions.get(job.id);
        if (!request?.archive) return;
        const chosen = (request.folders?.length ?? 0) + (request.files?.length ?? 0);
        this.dialogs.extract()?.open({
            path: request.archive,
            name: baseName(request.archive),
            folders: request.folders,
            files: request.files,
            what: chosen ? itemCount(chosen) : undefined,
            target: request.target,
            newFolder: request.newFolder,
        });
    }

    /** Several archives may each be extracted beside them (all of them: one that may not, and none is offered). */
    canExtractEach(items: LibraryItem[]): boolean {
        return items.length > 1 && items.every((item) => this.canExtractBeside(item));
    }

    /** Each archive into a new folder named after it, in the folder listed: one job each, in the panel. */
    async extractEach(items: LibraryItem[]): Promise<void> {
        const target = this.store.route().path;
        for (const item of items) await this.extract({ archive: item.path, target, newFolder: true });
    }

    /** The space lets the session move (or copy) somewhere. */
    allows(kind: FileJobKind): boolean {
        return this.config.can(kind === 'move' ? Rights.moveFiles : Rights.copyFiles);
    }

    /** The session may move or copy into the folder listed (`folder` of it, when given). */
    canInto(kind: FileJobKind, folder?: LibraryItem | null): boolean {
        if ((this.store.searching() && !folder) || this.config.place()?.access === 'read') return false;
        const right = kind === 'move' ? Rights.moveFiles : Rights.copyFiles;
        return folder
            ? this.store.can(right, folder) && this.config.can(right)
            : this.store.can(right) && !this.store.folderAccess()?.pathOnly;
    }

    /** Asks where to move or copy `items` (those the session may), then does it. False when none may. */
    pick(kind: FileJobKind, items: LibraryItem[]): boolean {
        const allowed = items.filter((item) => (kind === 'move' ? this.canMove(item) : this.canCopy(item)));
        if (!allowed.length) return false;
        this.dialogs.transfer()?.pick(kind, allowed);
        return true;
    }

    /** Ctrl+X, Ctrl+C: keeps the items for a paste. False when none may be moved or copied. */
    keep(kind: FileJobKind, items: LibraryItem[]): boolean {
        const allowed = items.filter((item) => (kind === 'move' ? this.canMove(item) : this.canCopy(item)));
        if (!allowed.length) return false;
        this.clipboard.set({ kind, items: allowed, connection: this.places.here() });
        this.toasts.show(keptToast(kind, allowed.length));
        return true;
    }

    /** Ctrl+V, Paste: what was cut or copied goes into `target` (a cut, once). False when there is nothing to paste. */
    paste(target: string): boolean {
        const clipboard = this.clipboard();
        if (!clipboard) return false;
        if (clipboard.kind === 'move') this.clipboard.set(null);
        const paths = clipboard.items.map((item) => item.path);
        void this.transfer(clipboard.kind, paths, target, { from: clipboard.connection, to: this.places.here() });
        return true;
    }

    /**
     * Moves or copies `paths` into `target` without picking a folder (paste, drop): a copy asks about the tags, a move
     * whether to keep the access of folders that would be seen by more people there. Between places, a transfer job.
     */
    async transfer(kind: FileJobKind, paths: string[], target: string, places = this.places.listed()): Promise<void> {
        const between = this.places.between(kind, paths, target, places);
        if (between) await this.follow(() => this.api.startTransfer(between), kind);
        if (between || this.places.handles(kind, paths, target, places.to)) return;
        if (kind === 'copy') {
            this.dialogs.transfer()?.ask({ kind, paths, target }, []);
            return;
        }
        const gains = await this.gains(paths, target);
        if (gains === null) return;
        if (gains.length) this.dialogs.transfer()?.ask({ kind, paths, target }, gains);
        else await this.start({ kind, paths, target });
    }

    /** Who would gain access to folders among `paths` moved into `target`; null when it could not be asked. */
    async gains(paths: string[], target: string) {
        try {
            return (await this.api.checkMove(paths, target)).gains;
        } catch (error) {
            this.toasts.error(couldNotStart('move', (error as Error).message));
            return null;
        }
    }

    /** Starts a job and follows it. */
    start(request: FileJobRequest): Promise<FileJobView | null> {
        return this.follow(() => this.api.startFileJob(request), request.kind);
    }

    async follow(started: () => Promise<FileJobView>, kind: FileJobKind | 'retry'): Promise<FileJobView | null> {
        let job: FileJobView;
        try {
            job = await started();
        } catch (error) {
            this.toasts.error(couldNotStart(kind, (error as Error).message));
            return null;
        }
        this.following.add(job.id);
        this.startedHere.add(job.id);
        this.jobs.update((jobs) => [job, ...jobs.filter((j) => j.id !== job.id)]);
        this.poll(0);
        return job;
    }

    async answer(job: FileJobView, choice: ConflictChoice, forAll: boolean): Promise<void> {
        try {
            await this.api.answerFileJob(job.id, choice, forAll);
        } catch (error) {
            this.toasts.error($localize`Could not send your answer: ${(error as Error).message}:reason:`);
        }
        this.replace({ ...job, conflict: null, state: 'running' });
        this.poll(0);
    }

    async cancel(job: FileJobView): Promise<void> {
        try {
            await this.api.cancelFileJob(job.id);
        } catch (error) {
            this.toasts.error($localize`Could not stop the operation: ${(error as Error).message}:reason:`);
        }
        this.poll(0);
    }

    /** Closes a finished job in the panel. */
    dismiss(job: FileJobView): void {
        this.dismissed.add(job.id);
        this.jobs.update((jobs) => jobs.filter((j) => j.id !== job.id));
    }

    /** May use `right` on `item` and in the folder listed (moves change it). */
    private may(right: string, item: LibraryItem): boolean {
        return this.store.can(right) && this.store.can(right, item);
    }

    private replace(job: FileJobView): void {
        this.jobs.update((jobs) => jobs.map((j) => (j.id === job.id ? job : j)));
    }

    /** Asks for the jobs while some of those followed run. */
    private poll(delay = POLL): void {
        clearTimeout(this.timer);
        this.timer = setTimeout(() => void this.refresh(), delay);
    }

    private async refresh(): Promise<void> {
        let jobs: FileJobView[];
        try {
            jobs = await this.api.fileJobs();
        } catch {
            this.poll(POLL * 4);
            return;
        }
        this.jobs.set(
            jobs.filter((job) => !this.dismissed.has(job.id) && (this.following.has(job.id) || !finished(job))),
        );
        for (const job of jobs) {
            if (!finished(job)) this.following.add(job.id);
            else if (this.following.delete(job.id)) this.ended(job);
        }
        if (jobs.some((job) => !finished(job))) this.poll();
    }

    /** A job followed has ended: the listing shows its result, a toast says it. */
    private ended(job: FileJobView): void {
        const done = job.results.filter((result) => result.status === 'done');
        // A merged folder went into one that held other items: Undo would take them too.
        const undoable = done.filter((result) => !result.merged);
        const route = this.store.route();
        const listed = route.path;
        const places = jobPlaces(job);
        const here = this.places.here();
        if (job.kind === 'move' && !route.q && places.from === here)
            this.store.applyRemoved(
                done
                    .filter(
                        (result) => parentPath(result.path) === listed && parentPath(result.newPath ?? '') !== listed,
                    )
                    .map((result) => result.path),
            );
        if (done.length && (route.q || (job.target === listed && places.to === here)))
            void this.store.load({ ...currentPosition(), loaded: this.store.items().length + done.length });

        const where = whereOf(job.target, this.places.nameOf(places.to));
        if (job.kind === 'extract') {
            this.archiveToasts.extracted(job, where);
            return;
        }
        if (job.kind === 'compress') {
            this.archiveToasts.compressed(job, where);
            return;
        }
        if (job.state === 'cancelled') this.toasts.show(stoppedToast(job.kind, done.length, where));
        else if (done.length) {
            const text = transferredToast(job.kind, done.length, where);
            const undo = this.startedHere.has(job.id) ? this.undo.actionOf(job, undoable, text) : null;
            const actions = [undo].filter((action) => action !== null);
            if (job.target !== listed || places.to !== here)
                actions.push({
                    label: $localize`Open`,
                    title: openHint(where),
                    run: () => this.store.navigate({ path: job.target, c: places.to }),
                    link: folderLink(job.target, places.to),
                });
            this.toasts.success(text, { timeout: 8000, actions });
        }
        const failed = job.results.filter((result) => result.status !== 'done' && result.status !== 'skipped');
        if (failed.length) this.toasts.error(notDoneToast(job.kind, failed), 8000);
    }
}

/** The job has ended, whether done or cancelled. */
export function finished(job: FileJobView): boolean {
    return job.state === 'completed' || job.state === 'cancelled';
}

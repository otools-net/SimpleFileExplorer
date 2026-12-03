import { signal, untracked } from '@angular/core';
import { Api } from '../../core/api/api.service';
import { ToastService } from '../../core/feedback/toast.service';
import { ArchiveListing } from '../format.models';
import { archiveTexts } from './archive-texts';
import { isListing, isReading, pause, READING_POLL_MS } from './archive-reading';
import { ArchiveState, Shown } from './archive-view.models';

/**
 * The first page of a folder, then larger ones while scrolling (keyset pages: one indexed range each on the server).
 */
const FIRST_PAGE = 200;
const NEXT_PAGE = 1000;

/** Where a folder is asked for: by its id (null: the top of the archive), or by its path inside the archive. */
export interface FolderWhere {
    folder?: number | null;
    at?: string | null;
}

/** What the folders of an archive need from its view. */
export interface ArchiveFoldersHost {
    api: Api;
    toasts: ToastService;
    archivePath(): string;
    /** The unlock the password given answered, sent with each request. */
    unlock(): string | null;
    /** A folder's first page is shown: nothing selected, at the top; the password asked when the list needs it. */
    listed(needsPassword: boolean): void;
}

/**
 * The folder of an archive shown: asked for until the server has read the archive's list, then its first page, and
 * the next pages as the rows scroll in.
 */
export class ArchiveFolders {
    readonly state = signal<ArchiveState>('loading');
    /** How far the server has read the archive's list, while it reads it. */
    readonly read = signal(0);
    /** Why nothing could be shown. */
    readonly message = signal('');
    readonly shown = signal<Shown | null>(null);

    private abort: AbortController | null = null;
    private loadingMore = false;

    constructor(private readonly host: ArchiveFoldersHost) {}

    /** Shows a folder (or the root): asks until the archive's list is read, then its first page. */
    async open(where: FolderWhere): Promise<void> {
        this.abort?.abort();
        const abort = (this.abort = new AbortController());
        this.loadingMore = false;
        if (!this.shown()) this.state.set('loading');
        try {
            for (;;) {
                const answer = await this.host.api.exploreArchive(
                    this.host.archivePath(),
                    { ...where, limit: FIRST_PAGE, unlock: this.host.unlock() },
                    abort.signal,
                );
                if (abort.signal.aborted) return;
                if (isListing(answer)) return this.showListing(answer);
                if (!isReading(answer)) {
                    this.fail(answer.detail ?? archiveTexts.cannotExplore());
                    return;
                }
                this.state.set('reading');
                this.read.set(answer.read);
                await pause(READING_POLL_MS, abort.signal);
            }
        } catch (error) {
            if (abort.signal.aborted) return;
            this.fail(archiveTexts.openProblem(error));
        }
    }

    /** The next page when `last`, the last row drawn (none: null), is within `ahead` rows of the last loaded. */
    moreIfNear(last: number | null, ahead: number): void {
        const shown = this.shown();
        if (!shown?.next || last === null) return;
        if (last >= shown.rows.length - ahead) untracked(() => void this.loadMore());
    }

    /** The view goes: what it asked for is no longer waited for. */
    destroy(): void {
        this.abort?.abort();
    }

    /** The next page of the folder shown, added to its rows (a failure: the next scroll asks again). */
    private async loadMore(): Promise<void> {
        const shown = this.shown();
        if (!shown?.next || this.loadingMore) return;
        this.loadingMore = true;
        const abort = this.abort;
        try {
            const answer = await this.host.api.exploreArchive(
                this.host.archivePath(),
                { folder: shown.listing.folder.id, after: shown.next, limit: NEXT_PAGE, unlock: this.host.unlock() },
                abort?.signal,
            );
            if (abort?.signal.aborted || this.shown() !== shown || !isListing(answer)) return;
            this.shown.set({ listing: shown.listing, rows: [...shown.rows, ...answer.items], next: answer.next });
        } catch {
            // The next scroll asks again.
        } finally {
            this.loadingMore = false;
        }
    }

    /** A folder's first page, at the top, nothing selected; the password asked when the list needs it. */
    private showListing(listing: ArchiveListing): void {
        this.shown.set({ listing, rows: listing.items, next: listing.next });
        this.state.set('ready');
        this.host.listed(listing.needsPassword);
    }

    /**
     * Nothing shown yet: the view says why. A folder that isn't there (Go to): the one shown stays, and a toast says
     * so.
     */
    private fail(message: string): void {
        if (this.shown()) {
            this.state.set('ready');
            this.host.toasts.error(message);
            return;
        }
        this.message.set(message);
        this.state.set('failed');
    }
}

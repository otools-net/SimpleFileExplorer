import { signal, untracked } from '@angular/core';
import { Api } from '../../core/api/api.service';
import { ToastService } from '../../core/feedback/toast.service';
import { archiveTexts } from './archive-texts';
import { pause, READING_POLL_MS } from './archive-reading';
import { Found } from './archive-view.models';

/** A search starts this long after the last key typed, with this many characters at least. */
const FIND_DELAY_MS = 300;
const FIND_MIN = 2;

/** What the search of an archive needs from its view. */
export interface ArchiveFindHost {
    api: Api;
    toasts: ToastService;
    /** The archive's path in the library. */
    archivePath(): string;
    /** The unlock the password given answered, sent with each request. */
    unlock(): string | null;
    /** The folder shown (This folder looks only there). */
    folderShown(): number | null;
    /** A new search started: the selection is cleared and the list scrolled to the top. */
    started(): void;
    /** The search ended: the selection is cleared. */
    stopped(): void;
}

/**
 * Find in an archive: a search of the whole archive (or of the folder shown) by name, while one is typed, its results
 * replacing the folder's rows and loaded in pages as they scroll in.
 */
export class ArchiveFind {
    /** The search's results so far; null while none is typed. */
    readonly found = signal<Found | null>(null);
    /** Find looks only right inside the folder shown (else in the whole archive). */
    readonly here = signal(false);

    private abort: AbortController | null = null;
    private timer: ReturnType<typeof setTimeout> | undefined;

    constructor(private readonly host: ArchiveFindHost) {}

    /** Typed in Find: the search starts after a pause; fewer than two characters, the folder again. */
    typed(text: string): void {
        clearTimeout(this.timer);
        const query = text.trim();
        if (query.length < FIND_MIN) {
            this.stop();
            return;
        }
        this.timer = setTimeout(() => void this.search(query, null), FIND_DELAY_MS);
    }

    /** This folder only, or the whole archive: what is typed is looked for again at once. */
    toggleHere(text: string): void {
        this.here.update((here) => !here);
        clearTimeout(this.timer);
        const query = text.trim();
        if (query.length >= FIND_MIN) void this.search(query, null);
    }

    /** The search stops (one waiting for the pause after typing too) and its results go. */
    stop(): void {
        clearTimeout(this.timer);
        this.abort?.abort();
        this.abort = null;
        if (this.found()) {
            this.found.set(null);
            this.host.stopped();
        }
    }

    /**
     * The next page of results when `last`, the last row drawn, is within `ahead` rows of the end of those found (none
     * drawn: null), unless one is being asked for.
     */
    moreIfNear(last: number | null, ahead: number): void {
        const found = this.found();
        if (found?.next && !found.searching && last !== null && last >= found.rows.length - ahead)
            untracked(() => void this.search(found.query, found.next));
    }

    /**
     * A page of the search (`after`: the next one, added to those found). A page the server cut short with nothing
     * found goes on at once; more come as the results scroll in.
     */
    private async search(query: string, after: string | null): Promise<void> {
        if (!after) this.begin(query);
        else this.found.update((found) => found && { ...found, searching: true });
        // `begin` made the controller; none once the search was stopped.
        const abort = this.abort;
        if (!abort) return;
        const folder = this.found()?.folder ?? null;
        try {
            await this.searchPages(query, folder, after, abort.signal);
        } catch (error) {
            if (abort.signal.aborted) return;
            this.found.update((found) => found && { ...found, next: null, searching: false });
            this.host.toasts.error(archiveTexts.searchFailed(error instanceof Error ? error.message : String(error)));
        }
    }

    private begin(query: string): void {
        this.abort?.abort();
        this.abort = new AbortController();
        this.found.set({
            query,
            folder: this.here() ? this.host.folderShown() : null,
            rows: [],
            next: null,
            searching: true,
        });
        this.host.started();
    }

    /** Asks for pages until one finds something or none is left, waiting while the archive's list is read. */
    private async searchPages(
        query: string,
        folder: number | null,
        after: string | null,
        signal: AbortSignal,
    ): Promise<void> {
        for (let cursor = after; ;) {
            const answer = await this.host.api.searchArchive(
                this.host.archivePath(),
                { q: query, ...(folder === null ? {} : { folder }), after: cursor, unlock: this.host.unlock() },
                signal,
            );
            if (signal.aborted) return;
            if ('read' in answer) {
                await pause(READING_POLL_MS, signal);
                continue;
            }
            const found = this.found();
            if (!found || found.query !== query || found.folder !== folder) return;
            this.found.set({
                query,
                folder,
                rows: [...found.rows, ...answer.items],
                next: answer.next,
                searching: answer.items.length === 0 && answer.next !== null,
            });
            if (answer.items.length > 0 || !answer.next) return;
            cursor = answer.next;
        }
    }
}

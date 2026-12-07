import { DestroyRef, inject, signal } from '@angular/core';
import { Api, API_BASE } from '../../core/api/api.service';
import { LibraryItem } from '../../core/models/models';
import { pathToken } from '../../core/paths';
import { isConvertedPicture } from '../../core/picture-formats';
import { pause, READING_POLL_MS } from '../archive/archive-reading';
import { FILE_SOURCE } from '../file-source';
import { ComicPage, ComicPages, ComicPagesAnswer } from './comic.models';
import { comicTexts } from './comic-texts';

/** Pictures of a folder read as its pages, at most (the server lists as many of an archive). */
export const MAX_FOLDER_PAGES = 10_000;

/** Items of a folder asked for at once. */
const FOLDER_PAGE_SIZE = 500;

/** Where the reader is in loading the pages. */
export type ComicLoad = 'loading' | 'ready' | 'empty' | 'locked' | 'failed';

/**
 * The pages of a comic book (comic-reader.md): an archive's pictures as the server lists them, in reading order, each
 * served by `files/comic/page`; or a folder's pictures, by name (the listing's natural order), loaded a few hundred
 * at a time, the first ones shown before the others come. Made in the reader's injection context.
 */
export class ComicPageSource {
    private readonly api = inject(Api);
    private readonly fileSource = inject(FILE_SOURCE);
    private readonly abort = new AbortController();

    readonly pages = signal<readonly ComicPage[]>([]);
    readonly state = signal<ComicLoad>('loading');
    /** Entries of the archive read so far, while the server reads its list; null otherwise. */
    readonly reading = signal<number | null>(null);
    /** More pages may come (a folder still being listed). */
    readonly loadingMore = signal(false);
    /** Not every page is there: a bound cut the list, or encrypted pictures were left out. */
    readonly incomplete = signal(false);
    readonly message = signal('');

    constructor() {
        inject(DestroyRef).onDestroy(() => this.abort.abort());
    }

    /** Loads the pages of `item`: a comic book, or a folder read as one. */
    async load(item: LibraryItem): Promise<void> {
        try {
            if (item.kind === 'directory') await this.loadFolder(item);
            else await this.loadArchive(item);
        } catch (error) {
            if (this.abort.signal.aborted) return;
            this.message.set(comicTexts.couldNotRead(error));
            this.state.set('failed');
        }
    }

    private async loadArchive(item: LibraryItem): Promise<void> {
        const answer = await this.archivePages(item.path);
        if (!answer) return;
        if (!('pages' in answer)) {
            this.message.set(answer.detail ?? comicTexts.notAComic());
            this.state.set('failed');
            return;
        }
        this.reading.set(null);
        this.incomplete.set(!answer.complete || answer.encrypted > 0);
        const token = pathToken(item.path);
        this.pages.set(
            answer.pages.map((page) => ({
                name: page.name,
                url: `${API_BASE}files/comic/page/${token}/${page.id}/${encodeURIComponent(page.name)}`,
            })),
        );
        this.state.set(answer.pages.length ? 'ready' : answer.needsPassword || answer.encrypted ? 'locked' : 'empty');
    }

    /** The server's list of pages, asked again while it reads the archive; null once the reader is gone. */
    private async archivePages(path: string): Promise<ComicPages | { detail?: string | null } | null> {
        for (;;) {
            const answer: ComicPagesAnswer = await this.api.comicPages(path, this.abort.signal);
            if (this.abort.signal.aborted) return null;
            if (!('read' in answer)) return answer;
            this.reading.set(answer.read);
            await pause(READING_POLL_MS, this.abort.signal);
        }
    }

    /** A folder's pictures by name, a listing page at a time; the reader starts with the first ones. */
    private async loadFolder(item: LibraryItem): Promise<void> {
        const found: ComicPage[] = [];
        this.loadingMore.set(true);
        // The server may give fewer items than asked (its own most): the next page starts after those given.
        for (let offset = 0; ;) {
            const listing = await this.api.browse(
                { path: item.path, offset, limit: FOLDER_PAGE_SIZE, sort: 'name', desc: false },
                this.abort.signal,
            );
            if (this.abort.signal.aborted) return;
            for (const file of listing.items)
                if (file.kind === 'image' && !isConvertedPicture(file))
                    found.push({ name: file.name, url: this.fileSource.original(file) });
            offset += listing.items.length;
            const end = offset >= listing.total || !listing.items.length;
            const full = found.length >= MAX_FOLDER_PAGES;
            this.pages.set(found.slice(0, MAX_FOLDER_PAGES));
            if (found.length) this.state.set('ready');
            if (end || full) {
                this.incomplete.set(full && !end);
                break;
            }
        }
        this.loadingMore.set(false);
        if (!found.length) this.state.set('empty');
    }
}

import { inject, WritableSignal } from '@angular/core';
import { Api } from '../core/api/api.service';
import { ConfigService } from '../core/config.service';
import { FolderSiblings, ListingPage, SortField } from './library.models';
import { LibraryRoute } from './library-route';
import { connectionPage, searchPage } from './connection-pages';
import { ListingItems } from './listing-items';

/** What `ListingPages` reads of the listing (`ListingStore`). */
export interface PagesHost {
    route: () => LibraryRoute;
    sort: () => SortField;
    /** The account may keep an order per folder: the folder's own is asked for. */
    folderOrders: () => boolean;
    /** The timeline view: the pages are a search of the pictures and videos by date taken, newest first. */
    timeline: () => boolean;
    generation: () => number;
    siblings: WritableSignal<FolderSiblings | null>;
}

/**
 * The requests of the listing: its pages (a folder of the library or of a connection, or a search) and the folders
 * around it, cancelled together when the listing changes. Made by `ListingStore`, in its injection context.
 */
export class ListingPages {
    private readonly api = inject(Api);
    private readonly config = inject(ConfigService);
    /** The current listing's requests: navigating cancels them, on the server too. */
    private requests = new AbortController();

    constructor(
        private readonly host: PagesHost,
        private readonly loaded: ListingItems,
    ) {}

    /** Cancelled when the listing changes. */
    get signal(): AbortSignal {
        return this.requests.signal;
    }

    /** A new listing: the requests of the one before are cancelled. */
    restart(): void {
        // A search typed letter by letter starts a query per pause: the outdated ones stop running on the server.
        this.requests.abort();
        this.requests = new AbortController();
    }

    /** Items loaded at a time: the search and browse page sizes are separate settings. */
    pageSize(): number {
        const config = this.config.value;
        const { q, col } = this.host.route();
        return q || col || this.host.timeline() ? config.searchPageSize : config.pageSize;
    }

    /** The first page, or the one following `previous` (the last page received). */
    fetch(previous: ListingPage | null, limit = this.pageSize()): Promise<ListingPage> {
        const route = this.host.route();
        const { c, path, q, desc } = route;
        const sort = this.host.sort();
        const signal = this.requests.signal;
        const after = previous && 'next' in previous ? previous.next : null;
        if (this.host.timeline()) return this.fetchAfter(after, limit);
        if (route.col) return this.api.collectionItems(route.col, { after, limit }, signal);
        if (q) return searchPage(this.api, this.config, route, { q, path, after, limit, sort, desc }, signal);
        const offset = this.loaded.nextOffset(previous);
        return c
            ? connectionPage(this.api, this.config, c, { path, offset, limit, sort, desc }, signal)
            : this.api.browse({ path, offset, limit, sort, desc, folderOrder: this.host.folderOrders() }, signal);
    }

    /** The timeline's page that follows the cursor `after` (null: the first page). */
    fetchAfter(after: string | null, limit = this.pageSize()): Promise<ListingPage> {
        const { path, q } = this.host.route();
        const ask = { q, path, after, limit, sort: 'taken' as const, desc: true, picturesAndVideos: true };
        return this.api.search(ask, this.requests.signal);
    }

    /**
     * Fetched after the listing, which comes first: the siblings list the parent folder, which can be a large one.
     * Asked in the sort of the current folder, so "next" is the folder the parent lists after this one.
     */
    loadSiblings(generation: number): void {
        const { c, path, q, desc } = this.host.route();
        if (q || c || !path) return;
        this.api
            .siblings({ path, sort: this.host.sort(), desc }, this.requests.signal)
            .then((siblings) => {
                if (generation === this.host.generation()) this.host.siblings.set(siblings);
            })
            .catch(() => {
                /* the previous/next buttons stay disabled */
            });
    }
}

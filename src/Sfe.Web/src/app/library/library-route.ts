import { ParamMap, Params } from '@angular/router';
import { FolderOrder } from '../core/models/models';
import { ListingPage, SortField } from './library.models';

/**
 * What the listing page shows; the URL's query string is the source of truth (`?c=&path=&q=&all=1&sort=&desc=1`,
 * `?col=` for a collection).
 */
export interface LibraryRoute {
    /** The collection listed, in its own order (collections.md); null or absent otherwise. */
    col?: number | null;
    /** The connection whose files are listed (`path` relative to its root); null or absent for the library. */
    c?: number | null;
    path: string;
    q: string;
    /**
     * The search runs everywhere: the library and every connection the session uses, each apart (`c` and `path` are
     * kept, for going back to searching there). Only with `q`.
     */
    all?: boolean;
    /** '' = the default, see `currentSort`. */
    sort: SortField | '';
    desc: boolean;
}

const SORTS = new Set<string>([
    'name',
    'modified',
    'size',
    'type',
    'path',
    'duration',
    'resolution',
    'rating',
    'taken',
    'artist',
]);

/** The sorts only a search has: they read the index (a folder is listed from disk) or group by folder. */
export const SEARCH_SORTS = new Set<SortField>(['path', 'duration', 'resolution', 'rating', 'taken', 'artist']);

/** The library page's address read into its route values; unknown values fall back to their defaults. */
export function readRoute(params: ParamMap): LibraryRoute {
    const sort = params.get('sort') ?? '';
    const connection = Number(params.get('c'));
    const collection = Number(params.get('col'));
    if (Number.isInteger(collection) && collection > 0) return { ...COLLECTION_ROUTE, col: collection };
    return {
        c: Number.isInteger(connection) && connection > 0 ? connection : null,
        path: params.get('path') || '',
        q: params.get('q') || '',
        ...(params.get('all') === '1' ? { all: true } : {}),
        sort: SORTS.has(sort) ? (sort as SortField) : '',
        desc: params.get('desc') === '1',
    };
}

/** The query parameters of a route; the empty ones are left out of the URL (`c` only for a connection). */
export function routeParams(route: LibraryRoute): Params {
    if (route.col) return { col: route.col, path: null, q: null, sort: null, desc: null };
    return {
        ...(route.c ? { c: route.c } : {}),
        path: route.path || null,
        q: route.q || null,
        ...(route.all && route.q ? { all: '1' } : {}),
        sort: route.sort || null,
        desc: route.desc ? '1' : null,
    };
}

/** A collection's route: no folder, no search, one order (its own). */
const COLLECTION_ROUTE: LibraryRoute = { c: null, path: '', q: '', sort: '', desc: false };

/** The address of the listing page showing the collection `id` (collections.md). */
export function collectionParams(id: number): Params {
    return routeParams({ ...COLLECTION_ROUTE, col: id });
}

/** The default sort: searches group results by folder (path order), a folder is listed by name. */
export function defaultSort(route: LibraryRoute): SortField {
    return route.q ? 'path' : 'name';
}

/** The sort in effect. A folder has no path, duration or resolution order: it lists by name instead. */
export function currentSort(route: LibraryRoute): SortField {
    const sort = route.sort || defaultSort(route);
    return SEARCH_SORTS.has(sort) && !route.q ? 'name' : sort;
}

/** The order a library folder listed keeps of its own (folder-order.md); null for a search or a connection's folder. */
export function folderOrderOf(route: LibraryRoute, listing: ListingPage | null): FolderOrder | null {
    return !route.q && !route.c && listing && 'folderOrder' in listing ? (listing.folderOrder ?? null) : null;
}

/** Where "back" returns to: the scroll position and how many items were loaded. */
export interface RestoreState {
    scrollY?: number;
    loaded?: number;
    /** Path of the item at the top of the screen, and its distance from the top (see `currentPosition`). */
    anchor?: string;
    anchorTop?: number;
}

/** The history state of the page as it was opened, before the router replaces it (see main.ts). */
export const initialHistoryState: RestoreState = readRestoreState(history.state);

/** The scroll position kept in a history state; what isn't there or isn't valid is left out. */
export function readRestoreState(state: unknown): RestoreState {
    if (!state || typeof state !== 'object') return {};
    const { scrollY, loaded, anchor, anchorTop } = state as Record<string, unknown>;
    return {
        scrollY: typeof scrollY === 'number' ? scrollY : undefined,
        loaded: typeof loaded === 'number' ? loaded : undefined,
        anchor: typeof anchor === 'string' ? anchor : undefined,
        anchorTop: typeof anchorTop === 'number' ? anchorTop : undefined,
    };
}

/**
 * The app's address of a folder (`Router.navigateByUrl`), the library's or a connection's (`c`): an Open kept with a
 * notification after a reload.
 */
export function folderLink(path: string, c: number | null = null): string {
    const params = new URLSearchParams();
    if (c) params.set('c', String(c));
    if (path) params.set('path', path);
    const query = params.toString();
    return query ? `/?${query}` : '/';
}

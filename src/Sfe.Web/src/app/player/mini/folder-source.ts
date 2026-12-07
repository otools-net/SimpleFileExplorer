import { Api } from '../../core/api/api.service';
import { LibraryItem } from '../../core/models/models';
import { SortField } from '../../library/library.models';
import { isPlayable } from './playable';

/** Items asked per page of a folder played (a folder of 100,000 files is never read at once). */
export const SOURCE_PAGE = 200;

/** A folder of the library played in its listing order, from `offset` (the items of the listing already read). */
export interface FolderSource {
    path: string;
    sort: SortField;
    desc: boolean;
    folderOrder: boolean;
    offset: number;
    /** Every page was read. */
    done: boolean;
}

/** The audio files of the next page of `source`, and the source moved past it. */
export async function nextPage(
    api: Api,
    source: FolderSource,
): Promise<{ files: LibraryItem[]; source: FolderSource }> {
    const { path, sort, desc, folderOrder, offset } = source;
    const page = await api.browse({ path, offset, limit: SOURCE_PAGE, sort, desc, folderOrder });
    const next = offset + page.items.length;
    return {
        files: page.items.filter(isPlayable),
        source: { ...source, offset: next, done: !page.items.length || next >= page.total },
    };
}

/** What `listingSource` reads of the listing (`ListingStore`). */
export interface ListedFolder {
    route(): { path: string; q: string; c?: number | null };
    listing(): { offset?: number; items: unknown[] } | null;
    hasMore(): boolean;
    timeline(): boolean;
    sort(): SortField;
    descending(): boolean;
    folderOrders(): boolean;
}

/**
 * The folder listed, to read on from where the listing stopped; null for a search, the timeline or a connection's
 * folder (the queue then holds what the listing loaded).
 */
export function listingSource(store: ListedFolder): FolderSource | null {
    const route = store.route();
    const page = store.listing();
    if (route.q || route.c || store.timeline() || !page || page.offset === undefined) return null;
    return {
        path: route.path,
        sort: store.sort(),
        desc: store.descending(),
        folderOrder: store.folderOrders(),
        offset: page.offset + page.items.length,
        done: !store.hasMore(),
    };
}

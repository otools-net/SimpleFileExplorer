import { Api } from '../core/api/api.service';
import { DirectoryListing, LibraryItem } from '../core/models/models';
import { SortField } from './library.models';

/** A folder's items loaded again (`ListingStore.refresh`): by path, in order, and the last page received. */
export interface LoadedAgain {
    loaded: Map<string, LibraryItem>;
    last: DirectoryListing;
}

/** The library folder listed, and its order. */
export interface FolderAsk {
    path: string;
    sort: SortField;
    desc: boolean;
    /** Only the items whose name contains it (the folder filter); '' or none for all. */
    nameFilter?: string;
}

/**
 * Fetches the first `wanted` items of a library folder again, page by page. Null when a page failed (seen at the
 * next change, or the next visit) or the listing changed meanwhile (`current` false).
 */
export async function browseAgain(
    api: Api,
    folder: FolderAsk,
    wanted: number,
    signal: AbortSignal,
    current: () => boolean,
): Promise<LoadedAgain | null> {
    // By path: an item met again on a later page (the folder changed meanwhile) keeps its first place.
    const loaded = new Map<string, LibraryItem>();
    let page: DirectoryListing;
    try {
        do {
            const { path, sort, desc, nameFilter } = folder;
            const limit = wanted - loaded.size;
            page = await api.browse({ path, offset: loaded.size, limit, sort, desc, nameFilter }, signal);
            if (!current()) return null;
            for (const item of page.items) loaded.set(item.path, loaded.get(item.path) ?? item);
        } while (loaded.size < wanted && page.items.length && page.offset + page.items.length < page.total);
    } catch {
        return null;
    }
    return { loaded, last: page };
}

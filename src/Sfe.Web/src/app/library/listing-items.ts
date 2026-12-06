import { signal } from '@angular/core';
import { DirectoryListing, LibraryItem } from '../core/models/models';
import { ListingPage } from './library.models';
import { changeItems, countAdded, countRemoved, insertItem } from './listing-changes';
import { ItemChange } from './listing-tags';

/**
 * The items of the listing loaded so far page by page, the last page received and the counts, kept in step with the
 * files made, renamed and deleted meanwhile. `ListingStore` makes it, fetches the pages and exposes its signals.
 */
export class ListingItems {
    readonly items = signal<LibraryItem[]>([]);
    /** The last browse or search page received. */
    readonly listing = signal<ListingPage | null>(null);
    readonly hasMore = signal(false);
    /** Number of items of the folder, or of the search's matches (`capped`: at least that many); null when unknown. */
    readonly total = signal<{ count: number; capped: boolean } | null>(null);
    /** Loaded items deleted since the last page came: the server's next page starts that much earlier. */
    private removedLoaded = 0;

    /** A new listing: nothing loaded nor counted yet. */
    clear(): void {
        this.items.set([]);
        this.hasMore.set(false);
        this.total.set(null);
        this.listing.set(null);
        this.removedLoaded = 0;
    }

    /** Appends a page received. */
    accept(page: ListingPage): void {
        this.listing.set(page);
        // A folder changed since its first page (a new folder, a rename) can list an item again on the next one.
        this.items.update((items) => {
            const loaded = new Set(items.map((item) => item.path));
            return [...items, ...page.items.filter((item) => !loaded.has(item.path))];
        });
        this.hasMore.set('hasMore' in page ? page.hasMore : page.offset + page.items.length < page.total);
        // A search counts its matches on its first page only.
        if (!('hasMore' in page)) this.total.set({ count: page.total, capped: false });
        else if (page.total != null) this.total.set({ count: page.total, capped: Boolean(page.totalCapped) });
    }

    /** Puts `items` before those loaded (the timeline, reading back from where it started); none loaded twice. */
    prepend(items: readonly LibraryItem[]): void {
        this.items.update((loaded) => {
            const known = new Set(loaded.map((item) => item.path));
            return [...items.filter((item) => !known.has(item.path)), ...loaded];
        });
    }

    /** The folder's items `loaded` again in place of those there were, `last` the last page of them. */
    replace(loaded: ReadonlyMap<string, LibraryItem>, last: DirectoryListing): void {
        this.removedLoaded = 0;
        this.listing.set(last);
        this.items.set([...loaded.values()]);
        this.hasMore.set(last.offset + last.items.length < last.total);
        this.total.set({ count: last.total, capped: false });
    }

    /** Where the page after `previous` (a folder's page; none: the first) starts on the server now. */
    nextOffset(previous: ListingPage | null): number {
        const offset =
            previous && 'offset' in previous
                ? Math.max(0, previous.offset + previous.items.length - this.removedLoaded)
                : 0;
        this.removedLoaded = 0;
        return offset;
    }

    /** Applies `change` to each item loaded. */
    change(change: ItemChange): void {
        this.items.update((items) => changeItems(items, change));
    }

    /** Adds `item` where the sort puts it among those loaded (see `insertItem`), and counts it. */
    add(item: LibraryItem, byName: boolean, desc: boolean): void {
        this.items.update((items) => insertItem(items, item, byName, desc));
        this.listing.update((page) => countAdded(page, item));
        this.total.update((total) => total && { ...total, count: total.count + 1 });
    }

    /** Takes the items at `gone` out, and out of the counts. False when none was loaded. */
    remove(gone: ReadonlySet<string>): boolean {
        const removed = this.items().filter((item) => gone.has(item.path));
        if (!removed.length) return false;
        this.items.update((items) => items.filter((item) => !gone.has(item.path)));
        this.listing.update((page) => countRemoved(page, removed));
        this.total.update((total) => total && { ...total, count: Math.max(0, total.count - removed.length) });
        this.removedLoaded += removed.length;
        return true;
    }
}

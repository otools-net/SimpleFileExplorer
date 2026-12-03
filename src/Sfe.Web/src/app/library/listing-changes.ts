import { LibraryItem } from '../core/models/models';
import { ListingPage } from './library.models';

/** `items` with `change` applied to each; the same array when it changed none (signals then see no change). */
export function changeItems(items: LibraryItem[], change: (item: LibraryItem) => LibraryItem): LibraryItem[] {
    let changed = false;
    const updated = items.map((item) => {
        const next = change(item);
        changed ||= next !== item;
        return next;
    });
    return changed ? updated : items;
}

/**
 * `items` with `item` added where the sort puts it among those loaded: by name (`byName`, `desc` reversing it), or at
 * the start of its kind for other sorts. Folders come first.
 */
export function insertItem(items: LibraryItem[], item: LibraryItem, byName: boolean, desc: boolean): LibraryItem[] {
    const folder = item.kind === 'directory';
    const sameKind = items
        .map((existing, index) => ({ existing, index }))
        .filter((e) => (e.existing.kind === 'directory') === folder);
    const after = byName
        ? sameKind.find((e) => compareNames(item.name, e.existing.name) * (desc ? -1 : 1) < 0)
        : sameKind[0];
    // Folders come first: a folder sorting after every loaded one goes before the first file.
    const last = sameKind.at(-1);
    const index = after?.index ?? (last ? last.index + 1 : folder ? 0 : items.length);
    return [...items.slice(0, index), item, ...items.slice(index)];
}

/** A folder's page counting `item` added to it; a search's page as it is. */
export function countAdded(page: ListingPage | null, item: LibraryItem): ListingPage | null {
    return page && 'directoryCount' in page
        ? {
              ...page,
              total: page.total + 1,
              ...(item.kind === 'directory'
                  ? { directoryCount: page.directoryCount + 1 }
                  : { fileCount: page.fileCount + 1 }),
          }
        : page;
}

/** A folder's page without the `removed` items in its counts; a search's page as it is. */
export function countRemoved(page: ListingPage | null, removed: readonly LibraryItem[]): ListingPage | null {
    const folders = removed.filter((item) => item.kind === 'directory').length;
    return page && 'directoryCount' in page
        ? {
              ...page,
              total: page.total - removed.length,
              directoryCount: page.directoryCount - folders,
              fileCount: page.fileCount - (removed.length - folders),
          }
        : page;
}

/** Names as the server sorts them: numbers by value (“Episode 2” before “Episode 10”), case and accents aside. */
function compareNames(a: string, b: string): number {
    return a.localeCompare(b, undefined, { numeric: true, sensitivity: 'base' });
}

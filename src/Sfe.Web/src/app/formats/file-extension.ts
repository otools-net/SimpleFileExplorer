import { LibraryItem } from '../core/models/models';

/**
 * The extension of the item's name, lower case without the dot ('' without one; `.gitignore` → `gitignore`). From
 * the name: the server's `extension` and the test fakes' differ (with or without the dot).
 */
export function extensionOf(item: LibraryItem): string {
    const dot = item.name.lastIndexOf('.');
    return dot >= 0 ? item.name.slice(dot + 1).toLowerCase() : '';
}

import { FolderAccessView, LibraryItem } from '../core/models/models';

/**
 * The folder rules of the folder listed (`access`, null when none apply) let `right` through there, or on `item` of
 * it: an entry named in its children (by name, case aside) has its own rights, the others the folder's.
 */
export function folderAllows(access: FolderAccessView | null, right: string, item?: LibraryItem | null): boolean {
    if (!access) return true;
    const children = access.children ?? {};
    const own = item
        ? (children[item.name] ??
          Object.entries(children).find(([name]) => name.toLowerCase() === item.name.toLowerCase())?.[1])
        : undefined;
    return (own ?? access).rights.includes(right);
}

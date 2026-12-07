import { ItemKind, LibraryItem } from '../core/models/models';

/**
 * What a public share gives (`api/v1/shared`): one file, a folder, items chosen by its owner, a folder that guests
 * only send files into (`drop`: they see nothing of it), or a collection's files in its order as they are now.
 */
export type SharedKind = 'file' | 'folder' | 'items' | 'drop' | 'collection';

/** A file or folder of a share, as the guests' routes answer it; `path` is passed back to them as it is. */
export interface SharedItem {
    name: string;
    /**
     * From the shared folder, or from the item's position in a share of items (`3`, `3/sub/x.jpg`), or a file's id in
     * a collection.
     */
    path: string;
    kind: ItemKind;
    extension: string | null;
    size: number | null;
    modified: string | null;
}

/** A share as its guests see it (`GET shared/{id}`, and `open` once it opened). */
export interface SharedSummary {
    id: number;
    name: string;
    kind: SharedKind;
    allowDownload: boolean;
    showSubfolders: boolean;
    /** The downloads left before the limit; null without a limit. */
    downloadsLeft: number | null;
    /** When the link stops working; null when it never does. */
    expires: string | null;
    itemCount: number;
    /** The file of a share of one file. */
    file: SharedItem | null;
    /** A drop link: the largest file it takes, in bytes; null when only its total limits a file. */
    maxFileBytes?: number | null;
}

/** A file being sent through a drop link: how much the server has. */
export interface SharedUpload {
    id: string;
    size: number;
    received: number;
}

/** The answer to `POST shared/open`: the share, or only that it needs its password. */
export interface SharedOpened {
    needsPassword: boolean;
    share: SharedSummary | null;
}

/** A page of a shared folder or of a share's items (≤ 200, folders first). */
export interface SharedItemPage {
    items: SharedItem[];
    total: number;
    /** The `from` of the next page; null on the last one. */
    next: number | null;
    /** A collection: the `after` of the next page; null on the last one, and for other links. */
    after?: string | null;
}

/** A shared item as the format views and players take it (they know library items). */
export function libraryItemOf(item: SharedItem): LibraryItem {
    return {
        name: item.name,
        path: item.path,
        kind: item.kind,
        extension: item.extension,
        size: item.size,
        modified: item.modified,
    };
}

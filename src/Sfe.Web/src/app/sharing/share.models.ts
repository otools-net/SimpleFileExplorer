/**
 * Public shares as the owner's routes give them (`api/v1/me/shares`, `api/v1/access/shares`;
 * agents/docs/features/public-shares.md).
 */

/**
 * `drop`: a folder that guests only send files into (agents/docs/features/file-drop.md); `collection`: one of the
 * owner's collections, read at each visit (collections.md).
 */
export type ShareKind = 'file' | 'folder' | 'items' | 'drop' | 'collection';
export type ShareStatus = 'working' | 'expired' | 'ended';
export type ShareEndReason = 'revoked' | 'deleted' | 'missing';

/** A public share, for its owner or the space's administrators. */
export interface PublicShareInfo {
    id: number;
    tenantId: number;
    userId: number;
    /** The owner's account name. */
    owner: string;
    kind: ShareKind;
    /** The file or folder, from the library's top; null for items and collections. */
    path: string | null;
    /** A link to a collection: its id. */
    collectionId?: number | null;
    /** A link to a collection: its name now; null once it is gone (or its space can't be read). */
    collectionName?: string | null;
    itemCount: number;
    label: string | null;
    hasPassword: boolean;
    allowDownload: boolean;
    showSubfolders: boolean;
    downloadLimit: number | null;
    downloadCount: number;
    /** A link that receives files: the most guests may send in all, in bytes. */
    dropLimit?: number | null;
    /** A link that receives files: the largest file, in bytes; null: no limit but the total. */
    dropFileLimit?: number | null;
    /** A link that receives files: the files received, and their bytes. */
    droppedFiles?: number;
    droppedBytes?: number;
    lastDropped?: string | null;
    openCount: number;
    lastOpened: string | null;
    created: string;
    expires: string | null;
    ended: string | null;
    endReason: ShareEndReason | null;
    status: ShareStatus;
    /** `share#<token>`, relative to the app, for the owner while the link works; null otherwise. */
    link: string | null;
}

/** A page of shares, newest first; `next` is the `before` of the page after it. */
export interface PublicSharePage {
    shares: PublicShareInfo[];
    next: number | null;
}

/** A share with its items (those of a share of items, in order). */
export interface PublicShareDetail {
    share: PublicShareInfo;
    items: string[];
}

/** The options of a share, as the dialog sends them. */
export interface ShareOptionsInput {
    label: string | null;
    expires: string | null;
    password: string | null;
    allowDownload: boolean;
    showSubfolders: boolean;
    downloadLimit: number | null;
    /** A folder that guests only send files into; the reading options are then ignored. */
    uploadOnly: boolean;
    /** With `uploadOnly`: the most guests may send in all, in bytes. */
    dropLimit: number | null;
    /** With `uploadOnly`: the largest file, in bytes; null: no limit but the total. */
    dropFileLimit: number | null;
}

/** What a new share gives: exactly one of `path`, `paths`, `query` (with the folder it searches) or `collection`. */
export interface ShareTargetInput {
    path?: string;
    paths?: string[];
    query?: string;
    folder?: string;
    collection?: number;
}

/** What `PATCH me/shares/{id}` changes; a value left out stays as it is. */
export interface ShareUpdateInput {
    label?: string;
    expires?: string;
    noExpiry?: boolean;
    password?: string;
    removePassword?: boolean;
    allowDownload?: boolean;
    showSubfolders?: boolean;
    downloadLimit?: number;
    noDownloadLimit?: boolean;
    dropLimit?: number;
    dropFileLimit?: number;
    noDropFileLimit?: boolean;
    newAddress?: boolean;
}

/** What the space allows (`api/config` `shares`): absent without `files.share` or `shares.manage`. */
export interface SharesConfig {
    /** Links can be made and work: the space's setting is on and the server is in External mode. */
    on: boolean;
    /** Longest life of a link, in days; 0: a link may never expire. */
    maxDays: number;
    requirePassword: boolean;
    maxItems: number;
    /** The most a link that receives files may take in all, in megabytes; 0: no maximum. */
    maxDropMegabytes?: number;
}

/** What the share dialog is asked to share. */
export type ShareAsk =
    | { kind: 'path'; path: string; name: string; folder: boolean }
    | { kind: 'items'; items: { path: string; name: string; folder: boolean }[] }
    | { kind: 'query'; query: string; folder: string; name: string }
    | { kind: 'collection'; id: number; name: string };

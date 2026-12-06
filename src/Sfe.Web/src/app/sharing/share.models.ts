/**
 * Public shares as the owner's routes give them (`api/v1/me/shares`, `api/v1/access/shares`;
 * agents/docs/features/public-shares.md).
 */

export type ShareKind = 'file' | 'folder' | 'items';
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
    /** The file or folder, from the library's top; null for items. */
    path: string | null;
    itemCount: number;
    label: string | null;
    hasPassword: boolean;
    allowDownload: boolean;
    showSubfolders: boolean;
    downloadLimit: number | null;
    downloadCount: number;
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
}

/** What a new share gives: exactly one of `path`, `paths` or `query` (with the folder it searches). */
export interface ShareTargetInput {
    path?: string;
    paths?: string[];
    query?: string;
    folder?: string;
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
}

/** What the share dialog is asked to share. */
export type ShareAsk =
    | { kind: 'path'; path: string; name: string; folder: boolean }
    | { kind: 'items'; items: { path: string; name: string; folder: boolean }[] }
    | { kind: 'query'; query: string; folder: string; name: string };

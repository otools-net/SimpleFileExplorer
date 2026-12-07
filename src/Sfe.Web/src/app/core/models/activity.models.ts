/** What a line of the activity tells (agents/docs/features/activity.md). */
export type ActivityKind = 'added' | 'moved' | 'copied' | 'renamed' | 'deleted' | 'restored' | 'tagged';

/** Who did it: an account, someone without one, or nobody (a scan found the files). */
export type ActivityActor = 'account' | 'visitor' | 'none';

/** A line of the activity, as the reader may see it (`GET activity`). */
export interface ActivityLine {
    id: number;
    kind: ActivityKind;
    /** The folder the items are in (were in, for a delete); empty for the top of the library. */
    path: string;
    /** The folder they came from (moves and copies), when the reader sees it. */
    from: string | null;
    actor: ActivityActor;
    /** The account's name today; null when it was deleted, or for others. */
    name: string | null;
    /** The reader did it. */
    mine: boolean;
    count: number;
    /** The items are folders. */
    folders: boolean;
    /** The first few names the reader may see. */
    names: string[];
    /** The tag given, or the old name of the one item renamed. */
    detail: string | null;
    at: string;
}

/** A page of the activity; `next` goes on from where it ends (null at the end). */
export interface ActivityList {
    items: ActivityLine[];
    next: string | null;
}

/** What a page of the activity asks for. */
export interface ActivityQuery {
    /** A folder: its lines and those of the folders below it. */
    path?: string;
    /** Kinds, comma-separated (`added,copied`). */
    kinds?: string;
    before?: string | null;
    limit?: number;
}

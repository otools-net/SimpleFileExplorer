/** A folder of a sync job: in a `connection` (null: the library), at `path` (relative to its root; '' the root). */
export interface SyncPlace {
    connection: number | null;
    path: string | null;
}

/** `copy`: new and changed files copied; `mirror`: also deletes what the source no longer has. */
export type SyncMode = 'copy' | 'mirror';

/** What a run did or would do with an item (`api/sync-jobs/{id}/dry-run`). */
export type SyncAction = 'copy' | 'replace' | 'adopt' | 'unchanged' | 'conflict' | 'delete';

export interface SyncProblem {
    path: string;
    kind: 'conflict' | 'failed' | 'leftOut';
    message: string;
}

export interface SyncCounts {
    copied: number;
    replaced: number;
    adopted: number;
    unchanged: number;
    conflicts: number;
    failed: number;
    leftOut: number;
    deleted: number;
    excluded: number;
    problems: SyncProblem[];
}

/** A run going on. */
export interface SyncRunView {
    started: string;
    folder: string | null;
    bytesDone: number;
    bytesTotal: number;
    dryRun: boolean;
    cancelling: boolean;
    counts: SyncCounts;
}

/** What a job is made of, as saved (`POST` / `PUT api/sync-jobs`). */
export interface SyncJobInput {
    name: string;
    source: SyncPlace;
    target: SyncPlace;
    mode: SyncMode;
    forGoodAllowed: boolean;
    exclusions: string[];
    deleteLimitPercent: number | null;
    deleteLimitCount: number | null;
}

/** A saved sync job (agents/docs/features/sync-jobs.md), with its run going on. */
export interface SyncJobView extends SyncJobInput {
    id: number;
    lastSourceFiles: number | null;
    ownerId: number;
    created: string;
    updated: string;
    lastRun: string | null;
    lastSummary: string | null;
    run: SyncRunView | null;
    /** How many schedules run it. */
    schedules: number;
    /** The soonest run of those schedules; null when none will run. */
    nextRun: string | null;
}

/** A line of a dry run's list. */
export interface SyncListItem {
    action: SyncAction;
    path: string;
    folder: boolean;
    size: number | null;
    files: number | null;
}

/** A page of a dry run's list; `ended` / `summary` null while it runs; `next` null at the end. */
export interface SyncDryRunPage {
    ended: string | null;
    summary: string | null;
    items: SyncListItem[];
    next: number | null;
}

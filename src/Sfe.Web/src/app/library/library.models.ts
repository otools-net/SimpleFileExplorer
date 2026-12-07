import type { DirectoryListing, FolderExclusions, ItemKind, LibraryItem } from '../core/models/models';
import type { TagUsage } from '../core/models/tag.models';
import type { ScanState } from '../core/models/task.models';
import type { FolderLevelName } from '../core/models/connection.models';

export type SortField =
    'name' | 'modified' | 'size' | 'type' | 'path' | 'duration' | 'resolution' | 'rating' | 'taken' | 'artist';

export interface TagSidebar {
    popular: TagUsage[];
    searched: TagUsage[];
    viewed: TagUsage[];
    lucky: TagUsage[];
    historyEnabled: boolean;
    /** The lists the settings switch off ("Most popular", "Last searched", "I feel lucky"); missing: shown. */
    showPopular?: boolean;
    showSearched?: boolean;
    showLucky?: boolean;
}

/** A folder or file kept in the sidebar's quick links (`api/me/quick-links`). */
/** The signed-in account's home folder in the library (`api/me/home-folder`). */
export interface HomeFolder {
    /** The one in effect; null for none. */
    path: string | null;
    name: string | null;
    /** A folder the account sees: false once moved or deleted, or while not made yet (SFE never makes it). */
    exists: boolean;
    /** The account chose it; false for its groups' default. */
    chosen: boolean;
    /** The group whose default applies when the account chooses none, and that default. */
    group: string | null;
    groupPath: string | null;
}

/** A file the account opened lately (`api/me/recent-files`), newest first. */
export interface RecentFile {
    path: string;
    name: string;
    kind: ItemKind;
    extension: string | null;
    /** When it was last opened (ISO, UTC). */
    openedAt: string;
    /** Still there and seen: false once moved outside SFE, deleted or hidden. */
    exists: boolean;
}

/**
 * A quick link: a folder, a file, or a saved search (`query` set: it searches the folder `path`, and `name` is the
 * name the user gave it).
 */
export interface QuickLink {
    /** Names the link to move, rename or remove it (absent from servers before saved searches). */
    id?: number;
    path: string;
    name: string;
    /** `directory`, or the kind of file by its extension, as it was when added; `directory` for a search. */
    kind: ItemKind;
    extension: string | null;
    /** False once it was moved, renamed or deleted (a search's folder). */
    exists: boolean;
    /** The search a search link runs; absent or null for a folder or file. */
    query?: string | null;
    /** The order of a search link's matches; absent or null for the search's default. */
    order?: { field: SortField; descending: boolean } | null;
}

/** A search to save in the quick links (`POST me/quick-links/search`). */
export interface SearchLinkAdd {
    name: string;
    query: string;
    path: string;
    /** Null for the search's default order. */
    sort: SortField | null;
    descending: boolean;
}

export type ExclusionKind = keyof FolderExclusions;

/**
 * A folder on the exclusion lists (Administration › Scanning › Excluded folders): which lists, and whether it is still
 * on the disk.
 */
export interface ExcludedFolder {
    path: string;
    scan: boolean;
    trickplay: boolean;
    thumbnails: boolean;
    exists: boolean;
}

/**
 * The space used and free on the disk holding the library, or in a connection's account (`api/storage`); numbers
 * null when not `reported`, `total` and `free` also when a provider gives only what is used.
 */
export interface StorageUsage {
    reported: boolean;
    used: number | null;
    total: number | null;
    free: number | null;
}

/** The signed-in account's home folder and its storage limit in the space (agents/docs/features/quotas.md). */
export interface OwnQuota {
    /** Root-relative; null when the account has no home folder. */
    home: string | null;
    /** What the home folder holds; null before it is counted. */
    usedBytes: number | null;
    /** Null when no limit holds. */
    limitBytes: number | null;
}

/** How many files and folders of the trash the session sees, counted up to 99 (`more` above). */
export interface TrashCount {
    count: number;
    more: boolean;
}

export interface SearchResults {
    query: string;
    path: string;
    items: LibraryItem[];
    limit: number;
    hasMore: boolean;
    next: string | null;
    /** Matches counted on the first page (null on the next ones), at most 10,000: `totalCapped` when there are more. */
    total?: number | null;
    totalCapped?: boolean;
}

export type ListingPage = DirectoryListing | SearchResults;

/** A page of a folder asked of the library (`api/browse`) or of a connection (`api/connections/{id}/browse`). */
export type BrowseAsk = {
    path: string;
    offset: number;
    limit: number;
    sort: SortField;
    desc: boolean;
    /** List the folder in the order the account keeps for it, if any (library folders only). */
    folderOrder?: boolean;
    /** Only the items whose name contains this text (the folder filter, folder-filter.md); '' or none for all. */
    nameFilter?: string;
};

/**
 * A page of a search asked of the library (`api/search`) or of a connection's index (`api/connections/{id}/search`).
 */
export type SearchAsk = {
    q: string;
    path: string;
    /** The `next` of the page before; null for the first page. */
    after: string | null;
    limit: number;
    sort: SortField;
    desc: boolean;
    /** Only the pictures and videos among the matches: what the timeline lists. */
    picturesAndVideos?: boolean;
};

/** How much of a connection its index holds in the library: what a search of it can find. */
export type SearchCoverage = 'none' | 'partial' | 'complete';

/** `GET api/connections/{id}/search`: a page of a search of a connection's files, from the library's index. */
export interface ConnectionSearchResults {
    connectionId: number;
    name: string;
    kind: string;
    /** Paths relative to the connection's root. */
    results: SearchResults;
    access: FolderLevelName;
    capabilities: Record<string, boolean | number | string | null>;
    coverage: SearchCoverage;
}

export interface FolderSiblings {
    path: string;
    previous: LibraryItem | null;
    next: LibraryItem | null;
    position: number;
    count: number;
}

/** A folder of the folder tree (`GET browse/folders`). */
export interface SubFolder {
    name: string;
    path: string;
    /** Whether it holds folders; null when the server couldn't tell cheaply (shown as one that may open). */
    hasChildren: boolean | null;
}

/** A page of a folder's sub-folders, in name order; `next` is the next page's `after`, null on the last one. */
export interface SubFolderPage {
    path: string;
    items: SubFolder[];
    total: number;
    next: string | null;
}

export interface FolderCover {
    path: string;
    items: LibraryItem[];
}

/** How keep alive goes in the space, as the change feed tells it: `none` when off or nothing pinged. */
export type KeepAliveState = 'none' | 'ok' | 'failing';

export interface ScanStatus {
    state: ScanState;
    path: string | null;
    startedAt: string | null;
    finishedAt: string | null;
    directoriesScanned: number;
    directoriesQueued: number;
    filesIndexed: number;
    removed: number;
    errors: number;
    currentDirectory: string | null;
    message: string | null;
    relinked: number;
    missing: number | null;
}

/** What the index holds of a folder and its sub-folders. */
export interface IndexedFolder {
    path: string;
    indexed: boolean;
    directories: number;
    files: number;
    taggedFiles: number;
    /** In the scans' excluded folders. */
    excluded: boolean;
    /** Files kept as missing files when the folder leaves the index (tags, a rating, favourites…). */
    keptFiles: number;
}

export interface RemovedFromIndex {
    path: string;
    directories: number;
    files: number;
    taggedFiles: number;
    excluded: boolean;
    /** Files kept as missing files (when relinking is on). */
    keptFiles: number;
}

/**
 * The last change this tab made to the items listed, as `ListingStore` applied it: an item renamed (its path before,
 * the item now), or items taken out (deleted, moved elsewhere). The viewer follows the file it shows with it.
 */
export type ListingEdit =
    { kind: 'renamed'; from: string; item: LibraryItem } | { kind: 'removed'; paths: readonly string[] };

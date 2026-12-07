import type { FileConflict } from '../../core/models/models';

/** A page of a comic book as the server lists it (`api/files/comic/pages`). */
export interface ComicEntry {
    /** Its id in the archive's listing: the page's address names it. */
    id: number;
    name: string;
    /** Its path in the archive. */
    path: string;
    size: number;
}

/** The pages of a comic book, in reading order. */
export interface ComicPages {
    pages: ComicEntry[];
    /** False when some pages may be missing (the archive's list stopped, or a bound of the server cut it). */
    complete: boolean;
    /** The archive's list is encrypted: no page can be listed. */
    needsPassword: boolean;
    /** Pictures left out because their data is encrypted. */
    encrypted: number;
}

/** What `api/files/comic/pages` answers: the pages, the reading of the archive's list so far, or a refusal (409). */
export type ComicPagesAnswer = ComicPages | { read: number } | FileConflict;

/** A page the reader shows: its name and the address of its picture. */
export interface ComicPage {
    name: string;
    url: string;
}

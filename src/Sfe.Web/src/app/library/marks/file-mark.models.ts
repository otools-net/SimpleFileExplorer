import type { LibraryItem } from '../../core/models/models';

/** Whether a file of the library is one of the account's favourites (`PUT me/favourites`). */
export interface FavouriteState {
    path: string;
    favourite: boolean;
}

/** The rating of a file of the library, the same for everyone in the space (`PUT file-ratings`). */
export interface RatingState {
    path: string;
    /** 1 to 5 stars; null when not rated. */
    rating: number | null;
}

/** Adds files to the account's favourites, or takes them out (`PUT me/favourites/batch`, `MAX_MARKED_AT_ONCE`). */
export interface FavouritesChange {
    paths: string[];
    favourite: boolean;
}

/** Gives files a rating, 0 taking it away (`PUT file-ratings/batch`, at most `MAX_MARKED_AT_ONCE`). */
export interface RatingsChange {
    paths: string[];
    rating: number;
}

/**
 * How far the account played or read a file of the library (`playback` of a listed item; watched-and-resume.md): a
 * video or audio file in seconds, a PDF in pages, a book in percent (of 100) with its exact place.
 */
export interface PlaybackSummary {
    /** Where it stopped: seconds, a PDF's page, a book's percentage read. */
    position: number;
    /** Its length in seconds (a PDF's pages, 100 for a book), when known. */
    duration: number | null;
    /** Played or read to the end, or marked as watched or read. */
    finished: boolean;
    /** A book's place (its EPUB CFI); absent or null for other files. */
    place?: string | null;
}

/** How far the account played a file, after a report or a change (`PUT me/playback`). */
export interface PlaybackState extends PlaybackSummary {
    path: string;
}

/** Where the player is in a file, or the reader in a document (`PUT me/playback`). */
export interface PlaybackReport {
    path: string;
    position: number;
    duration?: number | null;
    ended?: boolean;
    /** A book's place (its EPUB CFI). */
    place?: string | null;
}

/** The files the account started and didn't finish, the latest first (`GET me/playback/continue`). */
export interface ContinueListing {
    items: LibraryItem[];
}

/** Marks files as watched, or forgets how far they were played (`PUT me/playback/batch`). */
export interface WatchedChange {
    paths: string[];
    watched: boolean;
}

/** The most files one change may name (the server's `MarkTargets.MaxFilesPerChange`). */
export const MAX_MARKED_AT_ONCE = 1000;

/** The most stars a file gets. */
export const MAX_STARS = 5;

/** The search finding the account's favourites (the sidebar's Favourites, the dashboard's card). */
export const FAVOURITES_QUERY = 'fav:yes';

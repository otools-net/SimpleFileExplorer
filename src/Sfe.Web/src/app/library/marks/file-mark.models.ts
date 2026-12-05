/**
 * What the account thinks of a file of the library (`PUT me/marks`): agents/docs/features/favourites-and-ratings.md.
 */
export interface FileMark {
    path: string;
    favourite: boolean;
    /** 1 to 5 stars; null when not rated. */
    rating: number | null;
}

/** A change to the account's marks of one file: `favourite` or `rating` (0: none) left out stays as it is. */
export interface FileMarkChange {
    path: string;
    favourite?: boolean;
    rating?: number;
}

/** The same change to several files (`PUT me/marks/batch`, at most `MAX_MARKED_AT_ONCE`). */
export interface FileMarksChange {
    paths: string[];
    favourite?: boolean;
    rating?: number;
}

/** The most files one change may name (the server's `FileMarkService.MaxFilesPerChange`). */
export const MAX_MARKED_AT_ONCE = 1000;

/** The most stars a file gets. */
export const MAX_STARS = 5;

/** The search finding the account's favourites (the sidebar's Favourites, the dashboard's card). */
export const FAVOURITES_QUERY = 'fav:yes';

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

/** The most files one change may name (the server's `MarkTargets.MaxFilesPerChange`). */
export const MAX_MARKED_AT_ONCE = 1000;

/** The most stars a file gets. */
export const MAX_STARS = 5;

/** The search finding the account's favourites (the sidebar's Favourites, the dashboard's card). */
export const FAVOURITES_QUERY = 'fav:yes';

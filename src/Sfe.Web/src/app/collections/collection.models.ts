/** A collection as the account sees it (`api/collections`, agents/docs/features/collections.md). */
export interface CollectionView {
    id: number;
    name: string;
    /** The account made it, and alone may change it. */
    mine: boolean;
    /** The name of the account that made it; null once that account is gone. */
    owner: string | null;
    /** Everyone in the space sees it; false: its owner alone. */
    shared: boolean;
    /** The file shown for it (the chosen cover, else its first file the account sees); null for none. */
    cover: string | null;
    /** Its owner chose the cover. */
    coverChosen: boolean;
    createdAt: string;
    updatedAt: string;
    /** How many of its files the account sees: on the routes of one collection only. */
    count?: number | null;
}

/** The longest name of a collection (the server's `Collection.MaxNameLength`). */
export const COLLECTION_NAME_LENGTH = 200;

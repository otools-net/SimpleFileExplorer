import type { SaveImageResult, SavedImage } from '../core/models/config.models';

/**
 * Saving an edited picture over its original: its version, and whether this account may (`api/editor/images/access`).
 */
export interface EditedImageAccess {
    version: string;
    /** files.edit at its folder and the rule of Replace, and a JPEG, PNG or WebP file. */
    overwrite: boolean;
    /** The space deletes for good: no previous version is kept in the trash. */
    permanent: boolean;
    /** Where a copy may go (a server before 2.1 doesn't say: the folder for edited pictures, then). */
    copyPlaces?: EditedCopyPlaces;
}

/** Where this account may save a copy of the edited picture. */
export interface EditedCopyPlaces {
    /** The folder a copy goes to by default; null when it is the picture's own folder (one place, no question). */
    outputFolder: string | null;
    /** This account may add files there. */
    output: boolean;
    /** This account may add files next to the picture. */
    beside: boolean;
}

/** The edited picture was saved (the answer is not a refusal). */
export function isSavedImage(result: SaveImageResult): result is SavedImage {
    return 'width' in result;
}

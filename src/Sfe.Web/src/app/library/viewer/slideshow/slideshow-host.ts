import { Signal } from '@angular/core';
import { LibraryItem } from '../../../core/models/models';

/** What the slideshow reads of the viewer, and what it asks it to do (`ViewerSlideshow` makes it). */
export interface SlideshowHost {
    /** The file shown. */
    item: Signal<LibraryItem | null>;
    /** The browser can't play the video shown: it is treated as a picture. */
    unsupported: Signal<boolean>;
    /** The files of the listing loaded so far. */
    loaded(): readonly LibraryItem[];
    /**
     * The file `step` away from the one shown (-1 or 1) that `accept` takes, loading the next pages as needed (see
     * `ViewerSteps.target`); null when there is none.
     */
    target(step: -1 | 1, accept: (item: LibraryItem) => boolean): Promise<LibraryItem | null>;
    /** Shows `item` in the viewer; false when the file shown has changes the person keeps. */
    show(item: LibraryItem): boolean;
    /** The addresses the viewer loads for a picture (a large one's thumbnail first), to load them before it shows. */
    pictureUrls(item: LibraryItem): readonly string[];
    /** The viewer's stage, where taps pause the slideshow. */
    stage(): HTMLElement;
    /** The video element shown, if any. */
    video(): HTMLVideoElement | null;
    /** Ends the slideshow (the viewer stays open). */
    stop(): void;
}

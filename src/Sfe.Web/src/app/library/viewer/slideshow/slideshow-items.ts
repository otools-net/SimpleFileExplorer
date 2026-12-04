import { readPreference } from '../../../core/browser/preferences';
import { LibraryItem } from '../../../core/models/models';
import { formatOf } from '../../../formats/formats';

/** This browser's choice to play videos in the slideshow ('1'), kept by `SlideshowSettings`. */
export const VIDEOS_KEY = 'sfe.slideshow.videos';

/** Whether this browser plays videos in the slideshow (off unless chosen). */
export function videosInSlideshow(): boolean {
    return readPreference(VIDEOS_KEY) === '1';
}

/**
 * Which files the slideshow shows: the pictures the viewer shows itself, and the videos when `videos` is on. Audio
 * files and documents are skipped.
 */
export function slideshowAccepts(videos: boolean): (item: LibraryItem) => boolean {
    return (item) => {
        const view = formatOf(item)?.view;
        if (!view || !('builtin' in view)) return false;
        return view.builtin === 'image' || (videos && view.builtin === 'video');
    };
}

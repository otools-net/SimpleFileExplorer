import { signal } from '@angular/core';
import { readPreference, writePreference } from '../../../core/browser/preferences';
import { VIDEOS_KEY, videosInSlideshow } from './slideshow-items';

/** The times a picture can stay on the screen, in seconds. */
export const SLIDESHOW_INTERVALS = [3, 5, 10, 20] as const;
const DEFAULT_INTERVAL = 5;
const INTERVAL_KEY = 'sfe.slideshow.interval';
const SHUFFLE_KEY = 'sfe.slideshow.shuffle';

/** The slideshow's choices, kept in this browser (`sfe.slideshow.*`): its interval, shuffle, and videos played. */
export class SlideshowSettings {
    /** How long each picture stays, in seconds. */
    readonly interval = signal(readInterval());
    /** A random file of those loaded comes next, instead of the next one of the listing. */
    readonly shuffle = signal(readPreference(SHUFFLE_KEY) === '1');
    /** Videos are played through; off: they are skipped, as audio files and documents always are. */
    readonly videos = signal(videosInSlideshow());

    setInterval(seconds: number): void {
        this.interval.set(seconds);
        writePreference(INTERVAL_KEY, String(seconds));
    }

    toggleShuffle(): void {
        this.shuffle.update((on) => !on);
        writePreference(SHUFFLE_KEY, this.shuffle() ? '1' : '0');
    }

    toggleVideos(): void {
        this.videos.update((on) => !on);
        writePreference(VIDEOS_KEY, this.videos() ? '1' : '0');
    }
}

/** The interval this browser kept, if it is one of the choices. */
function readInterval(): number {
    const seconds = Number(readPreference(INTERVAL_KEY));
    return (SLIDESHOW_INTERVALS as readonly number[]).includes(seconds) ? seconds : DEFAULT_INTERVAL;
}

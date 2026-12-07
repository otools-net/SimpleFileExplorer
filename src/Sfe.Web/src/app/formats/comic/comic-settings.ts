import { signal } from '@angular/core';
import { readPreference, writePreference } from '../../core/browser/preferences';
import { ComicFit, ComicMode } from './comic-layout';

/** Where each comic was last read, in this browser: `{ path: page }` (as a PDF's pages). */
export const COMIC_PAGES_KEY = 'sfe.comic.pages';
export const COMIC_MODE_KEY = 'sfe.comic.mode';
export const COMIC_FIT_KEY = 'sfe.comic.fit';
export const COMIC_RTL_KEY = 'sfe.comic.rtl';

const MODES: readonly ComicMode[] = ['single', 'double', 'scroll'];
const FITS: readonly ComicFit[] = ['height', 'width', 'original'];

/**
 * How this browser reads comics (comic-reader.md): the layout, the size of the pages and the direction, kept for the
 * next comic. Per browser, as the reading preferences of text: a phone and a large screen want other layouts.
 */
export class ComicSettings {
    readonly modes = MODES;
    readonly fits = FITS;
    readonly mode = signal<ComicMode>(pick(readPreference(COMIC_MODE_KEY), MODES, 'single'));
    readonly fit = signal<ComicFit>(pick(readPreference(COMIC_FIT_KEY), FITS, 'height'));
    readonly rightToLeft = signal(readPreference(COMIC_RTL_KEY) === '1');

    setMode(mode: ComicMode): void {
        this.mode.set(mode);
        writePreference(COMIC_MODE_KEY, mode);
    }

    setFit(fit: ComicFit): void {
        this.fit.set(fit);
        writePreference(COMIC_FIT_KEY, fit);
    }

    toggleDirection(): void {
        this.rightToLeft.update((rightToLeft) => !rightToLeft);
        writePreference(COMIC_RTL_KEY, this.rightToLeft() ? '1' : '0');
    }
}

function pick<T extends string>(value: string | null, choices: readonly T[], fallback: T): T {
    return choices.includes(value as T) ? (value as T) : fallback;
}

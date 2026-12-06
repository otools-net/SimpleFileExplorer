import { computed, Injectable, signal } from '@angular/core';
import { readPreference, writePreference } from '../../core/browser/preferences';

const OPEN_PREFERENCE = 'sfe.details';
const WIDTH_PREFERENCE = 'sfe.details.width';

/** The panel's width in pixels: what it starts at, and its bounds when dragged. */
export const DETAILS_WIDTH = { initial: 320, min: 240, max: 560 } as const;

/** A width kept within the panel's bounds, in whole pixels. */
export function clampWidth(width: number): number {
    return Math.round(Math.min(Math.max(width, DETAILS_WIDTH.min), DETAILS_WIDTH.max));
}

/** Screens narrower than this keep the properties sheet: phones, also in landscape, and small tablets. */
const NARROW = '(max-width: 999px)';

/**
 * Whether the details panel is open, and how wide it is (agents/docs/features/details-panel.md): both kept per
 * browser. It sits on the right of the listing on large screens only; phones keep the properties sheet. Small and
 * eager, so the page lays the panel's frame out at once; the panel itself is a chunk of its own.
 */
@Injectable({ providedIn: 'root' })
export class DetailsPanel {
    private readonly narrowQuery = matchMedia(NARROW);

    /** The panel was opened (kept per browser): shown when the screen is large enough. */
    readonly open = signal(readPreference(OPEN_PREFERENCE) === 'open');
    readonly width = signal(clampWidth(Number(readPreference(WIDTH_PREFERENCE)) || DETAILS_WIDTH.initial));
    /** The screen is too narrow for a panel beside the listing, as a signal. */
    readonly narrowScreen = signal(this.narrowQuery.matches);
    readonly available = computed(() => !this.narrowScreen());
    readonly shown = computed(() => this.open() && this.available());

    constructor() {
        this.narrowQuery.addEventListener('change', () => this.narrowScreen.set(this.narrowQuery.matches));
    }

    toggle(): void {
        this.setOpen(!this.open());
    }

    setOpen(open: boolean): void {
        this.open.set(open);
        writePreference(OPEN_PREFERENCE, open ? 'open' : 'closed');
    }

    /** A new width, while dragging; `remember` keeps it for this browser (once the drag ends). */
    resize(width: number, remember = false): void {
        this.width.set(clampWidth(width));
        if (remember) writePreference(WIDTH_PREFERENCE, String(this.width()));
    }
}

import { effect, Injectable, signal } from '@angular/core';
import { readPreference, writePreference } from '../../core/browser/preferences';

/** The tile sizes the slider offers, in percent of the usual size (`files/grid.css`, the timeline's cells). */
export const TILE_SIZES = { min: 60, max: 200, step: 10, usual: 100 } as const;
const SIZE_KEY = 'sfe.tileSize';
const SHAPE_KEY = 'sfe.tileShape';

/**
 * How the grid lays its tiles out: `justified`, rows of one height where each tile takes the shape of its picture
 * (from the index's width and height, else learned when the preview loads; `files/grid.css`); `squares`, a grid of
 * square tiles with the pictures cropped to fill them.
 */
export type TileShape = 'justified' | 'squares';

/** A size kept by this browser, back within the slider's range; the usual size when none or not a number. */
export function readTileSize(): number {
    const kept = Number(readPreference(SIZE_KEY));
    if (!Number.isFinite(kept) || kept <= 0) return TILE_SIZES.usual;
    return Math.min(TILE_SIZES.max, Math.max(TILE_SIZES.min, Math.round(kept)));
}

/**
 * The size of the tiles of the grid views (the grid, the folders' cards, the timeline's cells), and the grid's shape
 * (justified rows or squares), kept per browser.
 * It is set on the page as `--tile-scale` (1 = the usual size), which the layouts multiply their sizes by.
 */
@Injectable({ providedIn: 'root' })
export class TileSize {
    /** In percent of the usual size. */
    readonly size = signal(readTileSize());
    /** The grid's layout: justified rows unless this browser keeps squares. */
    readonly shape = signal<TileShape>(readPreference(SHAPE_KEY) === 'squares' ? 'squares' : 'justified');

    constructor() {
        effect(() => document.documentElement.style.setProperty('--tile-scale', String(this.scale())));
    }

    /** The size as a factor of the usual one (1.5 = half as large again). */
    scale(): number {
        return this.size() / 100;
    }

    /** A new size from the slider: kept in this browser. */
    set(size: number): void {
        const kept = Math.min(TILE_SIZES.max, Math.max(TILE_SIZES.min, Math.round(size)));
        this.size.set(kept);
        writePreference(SIZE_KEY, String(kept));
    }

    /** Square tiles, or back to justified rows: kept in this browser. */
    setShape(shape: TileShape): void {
        this.shape.set(shape);
        writePreference(SHAPE_KEY, shape);
    }
}

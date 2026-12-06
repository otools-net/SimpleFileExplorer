import { LibraryItem } from '../../core/models/models';
import { filesBetween, HEADING_HEIGHT, sectionAt, sectionKey, TimelineLayout } from './timeline-layout';

/**
 * Files further than this from what is loaded are not read page by page to get there: the timeline starts again at
 * the month shown (`ListingTimeline.loadFrom`) instead.
 */
export const JUMP_AFTER = 600;

/** The loaded files (one run of the search, from the start of a month on) laid out by section. */
export interface TimelineRun {
    /** The loaded files of each section, by key, in order. */
    bySection: ReadonlyMap<string, readonly LibraryItem[]>;
    /** Index of the first and last section of the run among the layout's sections; -1 when nothing is loaded. */
    first: number;
    last: number;
    /** Sections whose files are all loaded (each one the run passed, and the last when nothing more comes). */
    complete: ReadonlySet<string>;
    /** How many files are loaded. */
    loaded: number;
}

/** What the timeline should load for what is on the screen. */
export type TimelineNeed =
    | { kind: 'none' }
    /** The next page after the files loaded. */
    | { kind: 'more' }
    /** Start again at the section (far from what is loaded). */
    | { kind: 'jump'; section: number }
    /** Read from the section to the first file loaded, and put it before. */
    | { kind: 'before'; section: number };

/** `items` (the run, in order) by section; `keys`: the sections' keys in the layout's order. */
export function readRun(items: readonly LibraryItem[], keys: readonly string[], hasMore: boolean): TimelineRun {
    const bySection = new Map<string, LibraryItem[]>();
    for (const item of items) {
        const key = sectionKey(item);
        const files = bySection.get(key);
        if (files) files.push(item);
        else bySection.set(key, [item]);
    }
    const indexes = [...bySection.keys()].map((key) => keys.indexOf(key)).filter((index) => index >= 0);
    const first = indexes.length ? Math.min(...indexes) : -1;
    const last = indexes.length ? Math.max(...indexes) : -1;
    const complete = new Set<string>();
    for (let index = Math.max(first, 0); index <= last; index++)
        if (index < last || !hasMore) complete.add(keys[index]);
    return { bySection, first, last, complete, loaded: items.length };
}

/** The counts of the sections whose files are all loaded: what the layout uses instead of the server's counts. */
export function loadedCounts(run: TimelineRun): Map<string, number> {
    return new Map([...run.complete].map((key) => [key, run.bySection.get(key)?.length ?? 0]));
}

/**
 * What to load so that the part of the timeline from `top` to `bottom` (pixels from its top) can be shown: nothing,
 * the next page, the files before the run (a few months up), or a new start at the month shown (far away).
 */
export function nextNeed(
    layout: TimelineLayout,
    run: TimelineRun,
    view: { top: number; bottom: number },
    hasMore: boolean,
): TimelineNeed {
    const shown = sectionAt(layout, Math.max(0, view.top));
    if (shown < 0) return { kind: 'none' };
    if (run.first < 0) return { kind: 'jump', section: shown };
    if (shown < run.first) {
        const before = filesBetween(layout, shown, run.first);
        return before <= JUMP_AFTER ? { kind: 'before', section: shown } : { kind: 'jump', section: shown };
    }
    const needed = filesUpTo(layout, run.first, view.bottom);
    if (!hasMore || needed <= run.loaded) return { kind: 'none' };
    return shown > run.last && needed - run.loaded > JUMP_AFTER ? { kind: 'jump', section: shown } : { kind: 'more' };
}

/** How many files there are from the start of section `first` to the end of the row at `y`. */
function filesUpTo(layout: TimelineLayout, first: number, y: number): number {
    const index = sectionAt(layout, y);
    const section = layout.sections[index];
    const rows = Math.max(0, Math.floor((y - section.top - HEADING_HEIGHT) / layout.cell) + 1);
    return filesBetween(layout, first, index) + Math.min(section.count, rows * layout.columns);
}

import { LibraryItem } from '../../core/models/models';
import { TimelineBuckets } from './timeline.models';

/** The key of the section of the files without a date taken (the last one). */
export const UNDATED = 'undated';

/** Height of a section's heading, in pixels (`timeline.css`, `.timeline-heading`). */
export const HEADING_HEIGHT = 48;

/** One month of the timeline (or the files without a date), placed before anything is loaded. */
export interface TimelineSection {
    /** `2024-07`, or `UNDATED`. */
    key: string;
    year: number | null;
    month: number | null;
    /** The search's cursor whose first page starts with this section. */
    after: string;
    /** The files it holds, as the counts say (or as loaded, once all of them are). */
    count: number;
    /** Its top, in pixels from the top of the timeline. */
    top: number;
    /** Its heading and its rows of square cells. */
    height: number;
}

/** The timeline placed in a width: sections, columns and the side of a cell. */
export interface TimelineLayout {
    sections: TimelineSection[];
    /** Its whole height, in pixels. */
    height: number;
    columns: number;
    /** The side of a (square) cell, in pixels. */
    cell: number;
}

/** The section of a file: the month of its date taken (`2024-07`), or `UNDATED`. */
export function sectionKey(item: LibraryItem): string {
    return item.takenAt ? item.takenAt.slice(0, 7) : UNDATED;
}

/** The side of a cell at the usual tile size, in pixels: smaller on a phone. */
export function cellSide(phone: boolean, scale = 1): number {
    return (phone ? 110 : 190) * scale;
}

/** How many cells a row of `width` pixels holds: about `side` pixels each (`cellSide`); 3 at least. */
export function timelineColumns(width: number, side: number): number {
    return Math.max(3, Math.round(width / side));
}

/**
 * The sections of `buckets`, newest first and the files without a date last, placed one under the other in `width`
 * pixels, in cells of about `side` pixels. `counts` overrides the count of a section by key (the loaded files of a
 * section read to its end).
 */
export function layoutTimeline(
    buckets: TimelineBuckets,
    width: number,
    side: number,
    counts: ReadonlyMap<string, number> = new Map(),
): TimelineLayout {
    const columns = timelineColumns(width, side);
    const cell = Math.max(1, Math.floor(width / columns));
    const sections: TimelineSection[] = [];
    let top = 0;
    const place = (key: string, year: number | null, month: number | null, after: string, counted: number) => {
        const count = counts.get(key) ?? counted;
        const height = count > 0 ? HEADING_HEIGHT + Math.ceil(count / columns) * cell : 0;
        sections.push({ key, year, month, after, count, top, height });
        top += height;
    };
    for (const { year, month, after, count } of buckets.months)
        place(`${year}-${String(month).padStart(2, '0')}`, year, month, after, count);
    if (buckets.undated > 0 || counts.get(UNDATED)) place(UNDATED, null, null, buckets.undatedAfter, buckets.undated);
    return { sections, height: top, columns, cell };
}

/** The index of the section at `y` pixels from the top of the timeline (the last one past its end); -1: none. */
export function sectionAt(layout: TimelineLayout, y: number): number {
    const { sections } = layout;
    let low = 0;
    let high = sections.length - 1;
    while (low < high) {
        const middle = Math.ceil((low + high) / 2);
        if (sections[middle].top <= y) low = middle;
        else high = middle - 1;
    }
    return sections.length ? low : -1;
}

/** How many files the sections from `from` up to (not including) `to` hold. */
export function filesBetween(layout: TimelineLayout, from: number, to: number): number {
    return layout.sections.slice(Math.max(0, from), Math.max(0, to)).reduce((sum, section) => sum + section.count, 0);
}

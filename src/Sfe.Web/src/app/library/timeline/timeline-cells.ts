import { LibraryItem } from '../../core/models/models';
import { HEADING_HEIGHT, sectionAt, TimelineLayout, TimelineSection } from './timeline-layout';
import { TimelineRun } from './timeline-run';

/** A square of the timeline on the screen: a loaded file, or the place of one still to load. */
export interface TimelineCell {
    /** The file's path, or the section and place of a file still to load. */
    key: string;
    top: number;
    left: number;
    item: LibraryItem | null;
    /** The first file of a day in its section: the day it was taken (`2024-07-14`). */
    day: string | null;
}

/** What the timeline draws between two heights: the sections' headings and the cells of their rows. */
export interface TimelineView {
    sections: TimelineSection[];
    cells: TimelineCell[];
}

/** The headings and cells of `layout` between `top` and `bottom` (pixels from the top of the timeline). */
export function cellsBetween(layout: TimelineLayout, run: TimelineRun, top: number, bottom: number): TimelineView {
    const sections: TimelineSection[] = [];
    const cells: TimelineCell[] = [];
    const first = sectionAt(layout, Math.max(0, top));
    for (let index = Math.max(first, 0); index < layout.sections.length; index++) {
        const section = layout.sections[index];
        if (section.top > bottom) break;
        if (section.height === 0) continue;
        sections.push(section);
        cells.push(...sectionCells(layout, section, run.bySection.get(section.key) ?? [], { top, bottom }));
    }
    return { sections, cells };
}

/** The cells of the rows of `section` that are between the two heights. */
function sectionCells(
    layout: TimelineLayout,
    section: TimelineSection,
    files: readonly LibraryItem[],
    view: { top: number; bottom: number },
): TimelineCell[] {
    const { cell, columns } = layout;
    const rowsTop = section.top + HEADING_HEIGHT;
    const rows = Math.ceil(section.count / columns);
    const firstRow = Math.max(0, Math.floor((view.top - rowsTop) / cell));
    const lastRow = Math.min(rows - 1, Math.floor((view.bottom - rowsTop) / cell));
    const cells: TimelineCell[] = [];
    for (let index = firstRow * columns; index < Math.min(section.count, (lastRow + 1) * columns); index++) {
        const item = files[index] ?? null;
        cells.push({
            key: item?.path ?? `${section.key}#${index}`,
            top: rowsTop + Math.floor(index / columns) * cell,
            left: (index % columns) * cell,
            item,
            day: item && isNewDay(files, index) ? (item.takenAt?.slice(0, 10) ?? null) : null,
        });
    }
    return cells;
}

/** The file at `index` was taken on another day than the one before it (dates compared on the camera's clock). */
function isNewDay(files: readonly LibraryItem[], index: number): boolean {
    const day = files[index].takenAt?.slice(0, 10);
    return Boolean(day) && (index === 0 || files[index - 1].takenAt?.slice(0, 10) !== day);
}

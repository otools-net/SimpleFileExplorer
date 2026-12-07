import { LibraryItem } from '../../core/models/models';
import { cellsBetween } from './timeline-cells';
import {
    cellSide,
    filesBetween,
    HEADING_HEIGHT,
    layoutTimeline,
    sectionAt,
    sectionKey,
    UNDATED,
} from './timeline-layout';
import { JUMP_AFTER, loadedCounts, nextNeed, readRun } from './timeline-run';
import { TimelineBuckets } from './timeline.models';

const BUCKETS: TimelineBuckets = {
    months: [
        { year: 2024, month: 7, count: 7, after: 'a2407' },
        { year: 2024, month: 1, count: 2, after: 'a2401' },
        { year: 2020, month: 8, count: 3000, after: 'a2008' },
    ],
    undated: 1,
    undatedAfter: '/',
};

/** 600 pixels wide, not a phone: 3 columns of 200 pixels. */
const WIDTH = 600;

function file(path: string, takenAt: string | null): LibraryItem {
    return { name: path, path, kind: 'image', extension: 'jpg', size: 1, modified: null, takenAt };
}

/** `count` files of the month `key` (`2024-07`), one a day from the 28th down. */
function month(key: string, count: number): LibraryItem[] {
    return Array.from({ length: count }, (_, i) =>
        file(`${key}/${i}.jpg`, `${key}-${String(28 - i).padStart(2, '0')}`),
    );
}

describe('timeline layout', () => {
    it('sizes each month from its count before anything is loaded, the files without a date last', () => {
        const layout = layoutTimeline(BUCKETS, WIDTH, cellSide(false));

        expect(layout.columns).toBe(3);
        expect(layout.cell).toBe(200);
        expect(layout.sections.map((s) => [s.key, s.top, s.height])).toEqual([
            ['2024-07', 0, HEADING_HEIGHT + 3 * 200],
            ['2024-01', HEADING_HEIGHT + 600, HEADING_HEIGHT + 200],
            ['2020-08', 2 * HEADING_HEIGHT + 800, HEADING_HEIGHT + 1000 * 200],
            [UNDATED, 3 * HEADING_HEIGHT + 800 + 200_000, HEADING_HEIGHT + 200],
        ]);
        expect(layout.height).toBe(4 * HEADING_HEIGHT + 800 + 200_000 + 200);
    });

    it('takes the loaded count of a month read to its end, and smaller cells on a phone', () => {
        const layout = layoutTimeline(BUCKETS, 360, cellSide(true), new Map([['2024-07', 2]]));

        expect(layout.columns).toBe(3);
        expect(layout.sections[0].count).toBe(2);
        expect(layoutTimeline(BUCKETS, 1100, cellSide(true)).columns).toBe(10);
    });

    it('takes larger or smaller cells from the tile size slider', () => {
        expect(layoutTimeline(BUCKETS, 1900, cellSide(false)).columns).toBe(10);
        expect(layoutTimeline(BUCKETS, 1900, cellSide(false, 2)).columns).toBe(5);
        expect(layoutTimeline(BUCKETS, 1900, cellSide(false, 0.5)).columns).toBe(20);
    });

    it('finds the section at a height, and counts the files between sections', () => {
        const layout = layoutTimeline(BUCKETS, WIDTH, cellSide(false));

        expect(sectionAt(layout, 0)).toBe(0);
        expect(sectionAt(layout, HEADING_HEIGHT + 600)).toBe(1);
        expect(sectionAt(layout, layout.height + 50)).toBe(3);
        expect(filesBetween(layout, 0, 2)).toBe(9);
        expect(sectionKey(file('x', '2024-07-14T10:30:15'))).toBe('2024-07');
        expect(sectionKey(file('y', null))).toBe(UNDATED);
    });
});

describe('timeline run', () => {
    const keys = ['2024-07', '2024-01', '2020-08', UNDATED];

    it('groups the loaded files by section; the sections passed are complete', () => {
        const run = readRun([...month('2024-07', 6), ...month('2024-01', 1)], keys, true);

        expect([run.first, run.last, run.loaded]).toEqual([0, 1, 7]);
        expect([...run.complete]).toEqual(['2024-07']);
        expect(loadedCounts(run)).toEqual(new Map([['2024-07', 6]]));
        expect([...readRun(month('2024-01', 2), keys, false).complete]).toEqual(['2024-01']);
    });

    it('asks for the next page, the months just above, or a new start far away', () => {
        const layout = layoutTimeline(BUCKETS, WIDTH, cellSide(false));
        const top = readRun(month('2024-07', 3), keys, true);
        const fromJanuary = readRun(month('2024-01', 2), keys, true);
        const far = layout.sections[2].top + 500 * 200;

        expect(nextNeed(layout, top, { top: 0, bottom: 200 }, true)).toEqual({ kind: 'none' });
        expect(nextNeed(layout, top, { top: 0, bottom: 700 }, true)).toEqual({ kind: 'more' });
        expect(nextNeed(layout, top, { top: 0, bottom: 700 }, false)).toEqual({ kind: 'none' });
        expect(nextNeed(layout, fromJanuary, { top: 0, bottom: 300 }, true)).toEqual({ kind: 'before', section: 0 });
        expect(nextNeed(layout, top, { top: far, bottom: far + 600 }, true)).toEqual({ kind: 'jump', section: 2 });
        expect(nextNeed(layout, readRun([], keys, false), { top: 0, bottom: 10 }, true)).toEqual({
            kind: 'jump',
            section: 0,
        });
        expect(JUMP_AFTER).toBeGreaterThan(0);
    });
});

describe('timeline cells', () => {
    it('draws the rows between two heights, loaded files or their places, the first of each day marked', () => {
        const layout = layoutTimeline(BUCKETS, WIDTH, cellSide(false));
        const files = [...month('2024-07', 3), file('2024-07/same-day.jpg', '2024-07-26T09:00:00')];
        const run = readRun(
            files,
            layout.sections.map((s) => s.key),
            true,
        );

        const view = cellsBetween(layout, run, 0, HEADING_HEIGHT + 250);

        expect(view.sections.map((s) => s.key)).toEqual(['2024-07']);
        expect(view.cells.map((c) => [c.key, c.top, c.left, c.day])).toEqual([
            ['2024-07/0.jpg', HEADING_HEIGHT, 0, '2024-07-28'],
            ['2024-07/1.jpg', HEADING_HEIGHT, 200, '2024-07-27'],
            ['2024-07/2.jpg', HEADING_HEIGHT, 400, '2024-07-26'],
            ['2024-07/same-day.jpg', HEADING_HEIGHT + 200, 0, null],
            ['2024-07#4', HEADING_HEIGHT + 200, 200, null],
            ['2024-07#5', HEADING_HEIGHT + 200, 400, null],
        ]);
    });
});

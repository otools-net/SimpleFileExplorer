import { ClientConfig } from '../core/models/config.models';
import { DashboardWidget, findWidget } from './dashboard-widgets';

/**
 * Where the dashboard's cards go: fixed columns, each a list of widget ids from top to bottom (no free grid). On a
 * phone the columns are shown one after the other.
 */
export interface DashboardLayout {
    columns: string[][];
}

/** The columns of every layout. */
export const DASHBOARD_COLUMNS = 2;

/** The layout of an account that has made none of its own. */
export const DEFAULT_LAYOUT: DashboardLayout = {
    columns: [
        ['files', 'places', 'searches', 'recentlyAdded', 'notifications', 'scan'],
        [
            'continue',
            'onThisDay',
            'recent',
            'favourites',
            'storage',
            'uploads',
            'connections',
            'tags',
            'tasks',
            'keepAlive',
        ],
    ],
};

/**
 * The layout written in `browse.dashboard`: ids by column, `,` between ids, `|` between columns. Empty (or absent,
 * from an older server): `DEFAULT_LAYOUT`. `|` alone is a layout without cards.
 */
export function parseLayout(text: string | null | undefined): DashboardLayout {
    if (!text?.trim()) return DEFAULT_LAYOUT;
    const columns = text.split('|').map((column) =>
        column
            .split(',')
            .map((id) => id.trim())
            .filter((id) => id.length > 0),
    );
    return { columns };
}

/** `columns` as `browse.dashboard` holds it (`parseLayout` reads it back). */
export function formatLayout(columns: readonly (readonly string[])[]): string {
    const padded = Array.from({ length: Math.max(DASHBOARD_COLUMNS, columns.length) }, (_, i) => columns[i] ?? []);
    return padded.map((column) => column.join(',')).join('|');
}

/** The ids of `arrangeLayout`'s answer, column by column. */
export function layoutIds(columns: readonly DashboardWidget[][]): string[][] {
    return columns.map((column) => column.map((widget) => widget.id));
}

/**
 * `edited` (the cards the session saw, rearranged) with the ids of `original` it was not shown put back at the end
 * of their column: a widget the account may not see today (a right, connections switched off) or one a later
 * version knows keeps its place in the saved layout.
 */
export function keepUnseen(edited: string[][], original: DashboardLayout, seen: ReadonlySet<string>): string[][] {
    const placed = new Set(edited.flat());
    const columns = edited.map((column) => [...column]);
    original.columns.forEach((ids, index) => {
        const column = columns[Math.min(index, columns.length - 1)];
        for (const id of ids) {
            if (seen.has(id) || placed.has(id)) continue;
            placed.add(id);
            column.push(id);
        }
    });
    return columns;
}

/**
 * The widgets of `layout` this session is shown, column by column: ids no widget has (a layout saved by a later
 * version, a widget removed) and widgets it may not see are left out, each widget once, extra columns appended to
 * the last one.
 */
export function arrangeLayout(
    layout: DashboardLayout,
    can: (right: string) => boolean,
    config: ClientConfig | null = null,
): DashboardWidget[][] {
    const seen = new Set<string>();
    const columns: DashboardWidget[][] = Array.from({ length: DASHBOARD_COLUMNS }, () => []);
    layout.columns.forEach((ids, index) => {
        const column = columns[Math.min(index, DASHBOARD_COLUMNS - 1)];
        for (const id of ids) {
            const widget = findWidget(id);
            if (!widget || seen.has(id) || !widget.shown(can, config)) continue;
            seen.add(id);
            column.push(widget);
        }
    });
    return columns;
}

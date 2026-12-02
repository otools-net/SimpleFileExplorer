import { JsonRow } from './json-tree';

/** What the tree's keys do besides moving the selection (`JsonViewComponent`). */
export interface TreeKeyActions {
    setOpen(row: JsonRow, open: boolean): void;
    showInSource(row: JsonRow): void;
    openAll(): void;
}

/** Rows a page key moves by. */
const PAGE_ROWS = 20;

/**
 * Arrows move and open as in a tree of files; Enter shows the member in the source, `*` opens all under it. `rows`
 * are the members shown (no "show more" row), `index` the one selected (-1: none). Returns where the selection goes
 * (an index of `rows`, maybe past its ends), or null for a key the tree leaves.
 */
export function treeKeyIndex(key: string, rows: JsonRow[], index: number, actions: TreeKeyActions): number | null {
    const row = index >= 0 ? rows[index] : null;
    switch (key) {
        case 'ArrowDown':
            return Math.min(rows.length - 1, index + 1);
        case 'ArrowUp':
            return Math.max(0, index - 1);
        case 'Home':
            return 0;
        case 'End':
            return rows.length - 1;
        case 'PageDown':
            return Math.min(rows.length - 1, index + PAGE_ROWS);
        case 'PageUp':
            return Math.max(0, index - PAGE_ROWS);
        case 'ArrowRight':
            if (row?.container && !row.expanded) actions.setOpen(row, true);
            else if (row?.container) return index + 1;
            return index;
        case 'ArrowLeft':
            if (row?.container && row.expanded) actions.setOpen(row, false);
            else if (row) return rows.findIndex((other) => other.id === row.id.slice(0, row.id.lastIndexOf('/')));
            return index;
        case ' ':
            if (row?.container) actions.setOpen(row, !row.expanded);
            return index;
        case 'Enter':
            if (row) actions.showInSource(row);
            return index;
        case '*':
            actions.openAll();
            return index;
        default:
            return null;
    }
}

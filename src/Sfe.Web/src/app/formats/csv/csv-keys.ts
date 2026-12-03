/** A cell of the CSV table by its place: its row in the order shown, its column. */
export interface CellPlace {
    row: number;
    column: number;
}

/** What the keys move within: the rows shown, the columns, the rows of a screen. */
export interface TableSize {
    rows: number;
    columns: number;
    page: number;
}

/**
 * Where a key moves the selected cell: the arrows by one, Page Up / Down by a screen, Home / End to the row's ends
 * (with Ctrl, the table's), kept inside the table; null for a key that doesn't move it. Nothing selected yet
 * (`from` null): the arrows and pages start at the first cell.
 */
export function movedCell(key: string, ctrl: boolean, from: CellPlace | null, size: TableSize): CellPlace | null {
    const moved = step(key, ctrl, from ?? { row: 0, column: 0 }, size);
    if (!moved) return null;
    const start = !from && (key.startsWith('Arrow') || key.startsWith('Page'));
    const { row, column } = start ? { row: 0, column: 0 } : moved;
    return {
        row: Math.max(0, Math.min(size.rows - 1, row)),
        column: Math.max(0, Math.min(size.columns - 1, column)),
    };
}

function step(key: string, ctrl: boolean, { row, column }: CellPlace, size: TableSize): CellPlace | null {
    switch (key) {
        case 'ArrowDown':
            return { row: row + 1, column };
        case 'ArrowUp':
            return { row: row - 1, column };
        case 'ArrowRight':
            return { row, column: column + 1 };
        case 'ArrowLeft':
            return { row, column: column - 1 };
        case 'PageDown':
            return { row: row + size.page, column };
        case 'PageUp':
            return { row: row - size.page, column };
        case 'Home':
            return { row: ctrl ? 0 : row, column: 0 };
        case 'End':
            return { row: ctrl ? size.rows - 1 : row, column: size.columns - 1 };
        default:
            return null;
    }
}

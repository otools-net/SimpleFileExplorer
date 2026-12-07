import type { CellObject, ParsingOptions, WorkBook, WorkSheet } from 'xlsx';
import { followableLink } from './rendered-document';

/*
 * What the spreadsheet view shows of a workbook (agents/docs/features/office-previews.md), read by SheetJS CE
 * (vendor/sheetjs, in the view's chunk): each sheet as rows of plain texts, bounded. Only the values the program saved
 * are shown: formulas are neither read nor computed, and nothing of the file becomes HTML (Angular writes the texts).
 */

/** The most sheets read and shown: a workbook with more says so. */
export const MAX_SHEETS = 50;
/** The most rows shown of a sheet (SheetJS stops reading a sheet there). */
export const MAX_ROWS = 1000;
/** The most columns shown of a sheet (A to CV). */
export const MAX_COLUMNS = 100;
/** The most cells shown of a sheet: a wide sheet shows fewer rows. */
export const MAX_CELLS = 50_000;

/** A cell as shown: its text as the program formats it, a link when it is one a person may follow. */
export interface SheetCell {
    readonly text: string;
    readonly numeric: boolean;
    readonly link: string | null;
}

/** A sheet as shown: its column letters, its rows (each as many cells as columns), and what was left out. */
export interface ShownSheet {
    readonly name: string;
    readonly columns: readonly string[];
    readonly rows: readonly (readonly SheetCell[])[];
    /** The number of the first row shown (1 unless the sheet starts lower). */
    readonly firstRow: number;
    /** Rows and columns of the sheet that are not shown (beyond the bounds). */
    readonly rowsLeft: number;
    readonly columnsLeft: number;
}

export interface ShownWorkbook {
    readonly sheets: readonly ShownSheet[];
    /** Sheets beyond `MAX_SHEETS`, not read. */
    readonly sheetsLeft: number;
}

/** SheetJS's functions this file uses: the module itself, or a fake in tests. */
export interface SheetReader {
    read(data: ArrayBuffer, options: ParsingOptions): WorkBook;
    readonly utils: {
        decode_range(range: string): { s: { r: number; c: number }; e: { r: number; c: number } };
        encode_col(column: number): string;
        format_cell(cell: CellObject): string;
    };
}

/**
 * How SheetJS reads: values only (no formulas, no HTML of rich texts, no styles, no macros, no other parts of the
 * file), dense sheets, at most `MAX_ROWS` rows of each of the first `MAX_SHEETS` sheets.
 */
export const READING: ParsingOptions = {
    type: 'array',
    dense: true,
    sheetRows: MAX_ROWS,
    sheets: Array.from({ length: MAX_SHEETS }, (_, i) => i),
    cellFormula: false,
    cellHTML: false,
    cellStyles: false,
    cellNF: false,
    cellText: true,
    bookVBA: false,
    bookFiles: false,
    bookDeps: false,
    WTF: false,
};

/** Reads `data` (the whole file) into the sheets shown: hidden sheets left out unless all are. */
export function readWorkbook(reader: SheetReader, data: ArrayBuffer): ShownWorkbook {
    const book = reader.read(data, READING);
    const names = book.SheetNames.slice(0, MAX_SHEETS);
    const visible = names.filter((_, i) => !book.Workbook?.Sheets?.[i]?.Hidden);
    const sheets = (visible.length ? visible : names)
        .filter((name) => book.Sheets[name])
        .map((name) => shownSheet(reader, name, book.Sheets[name]));
    return { sheets, sheetsLeft: Math.max(0, book.SheetNames.length - MAX_SHEETS) };
}

function shownSheet(reader: SheetReader, name: string, sheet: WorkSheet): ShownSheet {
    const ref = sheet['!ref'];
    if (!ref) return { name, columns: [], rows: [], firstRow: 1, rowsLeft: 0, columnsLeft: 0 };
    const read = reader.utils.decode_range(ref);
    // With `sheetRows`, `!fullref` keeps the size of the whole sheet.
    const full = reader.utils.decode_range(sheet['!fullref'] ?? ref);
    const columnCount = Math.min(read.e.c - read.s.c + 1, MAX_COLUMNS);
    const rowCount = Math.min(read.e.r - read.s.r + 1, Math.floor(MAX_CELLS / columnCount));
    const columns = Array.from({ length: columnCount }, (_, i) => reader.utils.encode_col(read.s.c + i));
    const rows: SheetCell[][] = [];
    for (let r = read.s.r; r < read.s.r + rowCount; r++) {
        const cells: SheetCell[] = [];
        for (let c = read.s.c; c < read.s.c + columnCount; c++) {
            cells.push(shownCell(reader, cellAt(sheet, r, c, columns[c - read.s.c])));
        }
        rows.push(cells);
    }
    return {
        name,
        columns,
        rows,
        firstRow: read.s.r + 1,
        rowsLeft: Math.max(0, full.e.r - read.s.r + 1 - rowCount),
        columnsLeft: Math.max(0, full.e.c - read.s.c + 1 - columnCount),
    };
}

/** The cell at row `r`, column `c` (from 0, its letters `column`), dense or not. */
function cellAt(sheet: WorkSheet, r: number, c: number, column: string): CellObject | undefined {
    const dense = sheet['!data'] as CellObject[][] | undefined;
    return dense ? dense[r]?.[c] : (sheet[`${column}${r + 1}`] as CellObject | undefined);
}

const EMPTY: SheetCell = { text: '', numeric: false, link: null };

function shownCell(reader: SheetReader, cell: CellObject | undefined): SheetCell {
    if (!cell || cell.t === 'z') return EMPTY;
    let text: string;
    try {
        text = cell.w ?? reader.utils.format_cell(cell);
    } catch {
        text = cell.v === undefined ? '' : String(cell.v);
    }
    return { text, numeric: cell.t === 'n' || cell.t === 'd', link: followableLink(cell.l?.Target ?? '') };
}

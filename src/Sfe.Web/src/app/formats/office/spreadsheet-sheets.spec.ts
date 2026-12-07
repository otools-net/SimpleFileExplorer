import * as XLSX from 'xlsx';
import { MAX_COLUMNS, MAX_ROWS, MAX_SHEETS, readWorkbook, READING } from './spreadsheet-sheets';
import { leftOutText } from './spreadsheet-texts';

/** A workbook of `sheets` (name: rows), written by SheetJS as `bookType`, as the bytes of its file. */
function file(sheets: Record<string, unknown[][]>, bookType: XLSX.BookType = 'xlsx'): ArrayBuffer {
    const book = XLSX.utils.book_new();
    for (const [name, rows] of Object.entries(sheets))
        XLSX.utils.book_append_sheet(book, XLSX.utils.aoa_to_sheet(rows), name);
    return written(book, bookType);
}

function written(book: XLSX.WorkBook, bookType: XLSX.BookType = 'xlsx'): ArrayBuffer {
    return XLSX.write(book, { type: 'array', bookType }) as ArrayBuffer;
}

describe('readWorkbook', () => {
    it('shows the sheets as rows of the texts saved, numbers marked', () => {
        const shown = readWorkbook(
            XLSX,
            file({
                Costs: [
                    ['What', 'Cost'],
                    ['Hut', 180],
                ],
                People: [['Ana', 3]],
            }),
        );

        expect(shown.sheets.map((sheet) => sheet.name)).toEqual(['Costs', 'People']);
        const costs = shown.sheets[0];
        expect(costs.columns).toEqual(['A', 'B']);
        expect(costs.rows.map((row) => row.map((cell) => cell.text))).toEqual([
            ['What', 'Cost'],
            ['Hut', '180'],
        ]);
        expect(costs.rows[1][1].numeric).toBe(true);
        expect(costs.rows[1][0].numeric).toBe(false);
        expect(costs.firstRow).toBe(1);
        expect(leftOutText(costs, shown.sheetsLeft)).toBe('');
    });

    it('reads OpenDocument and the older Excel files too', () => {
        for (const bookType of ['ods', 'xls', 'xlsb'] as const) {
            const shown = readWorkbook(XLSX, file({ Costs: [['Hut', 180]] }, bookType));
            expect(
                shown.sheets[0].rows[0].map((cell) => cell.text),
                bookType,
            ).toEqual(['Hut', '180']);
        }
    });

    it('shows the value saved for a formula, never the formula, and asks SheetJS for values only', () => {
        const sheet = XLSX.utils.aoa_to_sheet([[1, 2, 0]]);
        sheet['C1'] = { t: 'n', v: 3, f: 'A1+B1' };
        const book = XLSX.utils.book_new();
        XLSX.utils.book_append_sheet(book, sheet, 'Sum');

        const shown = readWorkbook(XLSX, written(book));

        expect(shown.sheets[0].rows[0][2].text).toBe('3');
        expect(READING).toMatchObject({ cellFormula: false, cellHTML: false, bookVBA: false, sheetRows: MAX_ROWS });
    });

    it('keeps the links to web pages and mails, and drops the others', () => {
        const sheet = XLSX.utils.aoa_to_sheet([['hut', 'mail', 'script', 'place']]);
        sheet['A1'].l = { Target: 'https://example.com/hut' };
        sheet['B1'].l = { Target: 'mailto:ana@example.com' };
        sheet['C1'].l = { Target: 'javascript:alert(1)' };
        sheet['D1'].l = { Target: '#Other!A1' };
        const book = XLSX.utils.book_new();
        XLSX.utils.book_append_sheet(book, sheet, 'Links');

        const links = readWorkbook(XLSX, written(book)).sheets[0].rows[0].map((cell) => cell.link);

        expect(links).toEqual(['https://example.com/hut', 'mailto:ana@example.com', null, null]);
    });

    it('leaves hidden sheets out', () => {
        const book = XLSX.utils.book_new();
        XLSX.utils.book_append_sheet(book, XLSX.utils.aoa_to_sheet([['shown']]), 'Shown');
        XLSX.utils.book_append_sheet(book, XLSX.utils.aoa_to_sheet([['hidden']]), 'Hidden');
        XLSX.utils.book_set_sheet_visibility(book, 'Hidden', 1);

        expect(readWorkbook(XLSX, written(book)).sheets.map((sheet) => sheet.name)).toEqual(['Shown']);
    });

    it('shows at most so many rows, columns and sheets, and says what it leaves out', () => {
        const wide = [Array.from({ length: MAX_COLUMNS + 5 }, (_, i) => i)];
        const long = Array.from({ length: MAX_ROWS + 20 }, (_, i) => [i]);
        const sheets: Record<string, unknown[][]> = { Wide: wide, Long: long };
        for (let i = 0; i < MAX_SHEETS; i++) sheets[`S${i}`] = [[i]];

        const shown = readWorkbook(XLSX, file(sheets));

        expect(shown.sheets).toHaveLength(MAX_SHEETS);
        expect(shown.sheetsLeft).toBe(2);
        const [wideShown, longShown] = shown.sheets;
        expect(wideShown.columns).toHaveLength(MAX_COLUMNS);
        expect(wideShown.columnsLeft).toBe(5);
        expect(longShown.rows).toHaveLength(MAX_ROWS);
        expect(longShown.rowsLeft).toBe(20);
        expect(leftOutText(longShown, 0)).toBe(
            'This sheet has 20 more rows than SFE shows here. Download the spreadsheet to see all of it.',
        );
        expect(leftOutText(wideShown, shown.sheetsLeft)).toBe(
            'This sheet has 5 more columns than SFE shows here. The spreadsheet has 2 more sheets than SFE shows ' +
                'here. Download the spreadsheet to see all of it.',
        );
    });

    it('shows an empty sheet without rows', () => {
        const book = XLSX.utils.book_new();
        XLSX.utils.book_append_sheet(book, XLSX.utils.aoa_to_sheet([]), 'Empty');

        expect(readWorkbook(XLSX, written(book)).sheets[0].rows).toEqual([]);
    });
});

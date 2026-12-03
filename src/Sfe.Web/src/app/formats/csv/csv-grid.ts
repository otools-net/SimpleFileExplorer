import { computed, signal } from '@angular/core';
import { writePreference, readPreference } from '../../core/browser/preferences';
import {
    columnsOf,
    CsvDelimiter,
    CsvTable,
    filterRecords,
    parseCsv,
    shownCell,
    SortDirection,
    sortRecords,
} from './csv-table';
import { csvTexts, tableCounts } from './csv-texts';

export const CSV_HEADER_KEY = 'sfe.csv.header';
/** How long typing pauses before the filter takes what is typed in it. */
const FILTER_DELAY_MS = 200;

/** The cell selected: a record (its position in the file's rows) and a column. */
export interface CellPosition {
    readonly record: number;
    readonly column: number;
}

/**
 * The table of a CSV file as `CsvViewComponent` shows it: the text as last parsed, the separator, the header row, the
 * filter, the sort and the cell selected, and the records, columns and counts they make.
 */
export class CsvGrid {
    /** The text as last parsed (as loaded, or as typed). */
    readonly text = signal<string | null>(null);
    readonly header = signal(readPreference(CSV_HEADER_KEY) !== '0');
    readonly delimiter = signal<CsvDelimiter>('auto');
    readonly query = signal('');
    /** The filter as applied (a moment after typing). */
    private readonly applied = signal('');
    readonly sort = signal<{ column: number; direction: SortDirection } | null>(null);
    readonly selected = signal<CellPosition | null>(null);
    private filterLater: ReturnType<typeof setTimeout> | undefined;

    private readonly table = computed<CsvTable | null>(() => {
        const text = this.text();
        return text === null ? null : parseCsv(text, this.delimiter());
    });
    readonly problems = computed(() => this.table()?.problems ?? []);
    /** The first record that isn't the header. */
    readonly first = computed(() => (this.header() && this.table()?.rows.length ? 1 : 0));
    readonly columns = computed(() => {
        const table = this.table();
        return table ? columnsOf(table.rows, this.header()) : [];
    });
    /** The records shown, in the order shown: filtered, then sorted. */
    readonly order = computed(() => {
        const table = this.table();
        if (!table) return [];
        const records = filterRecords(table.rows, this.first(), this.applied());
        const sort = this.sort();
        const column = sort ? this.columns()[sort.column] : null;
        return sort && column ? sortRecords(records, table.rows, sort.column, column.numeric, sort.direction) : records;
    });
    /** The grid's columns: the row numbers', then each column's, in characters plus the cells' padding and border. */
    readonly template = computed(() => {
        const digits = String(this.table()?.rows.length ?? 0).length;
        return [
            `calc(${digits + 1}ch + 17px)`,
            ...this.columns().map((column) => `calc(${column.width}ch + 17px)`),
        ].join(' ');
    });
    readonly counts = computed(() => {
        const table = this.table();
        if (!table) return '';
        const counts = {
            shown: this.order().length,
            total: table.rows.length - this.first(),
            columns: this.columns().length,
            filtered: !!this.applied().trim(),
        };
        return tableCounts(counts, table.delimiter);
    });
    readonly selectedValue = computed(() => {
        const position = this.selected();
        const table = this.table();
        const column = position ? this.columns()[position.column] : null;
        if (!position || !table || !column || position.record >= table.rows.length) return null;
        const text = table.rows[position.record][position.column] ?? '';
        const row = position.record - this.first() + 1;
        return { text, row, column: column.name, label: csvTexts.cell(row, column.name, shownCell(text).slice(0, 60)) };
    });

    /** @param backToTop scrolls the table back to its first row (the rows shown changed order). */
    constructor(private readonly backToTop: () => void) {}

    cell(record: number, column: number): string {
        return shownCell(this.table()?.rows[record]?.[column]);
    }

    isSelected(record: number, column: number): boolean {
        const selected = this.selected();
        return selected?.record === record && selected.column === column;
    }

    sortOf(column: number): SortDirection | null {
        const sort = this.sort();
        return sort?.column === column ? sort.direction : null;
    }

    /** Sorts by `column`: ascending, then descending, then as in the file. */
    sortBy(column: number): void {
        const current = this.sortOf(column);
        this.sort.set(
            current === null
                ? { column, direction: 'ascending' }
                : current === 'ascending'
                  ? { column, direction: 'descending' }
                  : null,
        );
        this.backToTop();
    }

    toggleHeader(): void {
        this.header.update((header) => !header);
        writePreference(CSV_HEADER_KEY, this.header() ? '1' : '0');
        this.sort.set(null);
        this.selected.set(null);
    }

    setDelimiter(delimiter: CsvDelimiter): void {
        this.delimiter.set(delimiter);
        this.sort.set(null);
        this.selected.set(null);
    }

    /** Filters the records on `query` once typing pauses. */
    setQuery(query: string): void {
        this.query.set(query);
        clearTimeout(this.filterLater);
        this.filterLater = setTimeout(() => {
            this.applied.set(query);
            this.backToTop();
        }, FILTER_DELAY_MS);
    }

    /** The view is gone: no filter runs any more. */
    dispose(): void {
        clearTimeout(this.filterLater);
    }
}

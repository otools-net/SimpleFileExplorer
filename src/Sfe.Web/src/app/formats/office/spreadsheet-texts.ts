import { icu } from '../../core/i18n/icu';
import { ShownSheet } from './spreadsheet-sheets';

/**
 * What the spreadsheet view doesn't show of a sheet and of its workbook (office-previews.md), said in sentences; empty
 * when it shows all of it.
 */
export function leftOutText(sheet: ShownSheet | null, sheetsLeft: number): string {
    const parts: string[] = [];
    const rows = sheet?.rowsLeft ?? 0;
    const columns = sheet?.columnsLeft ?? 0;
    if (rows && columns) {
        parts.push(
            icu(
                $localize`This sheet has {rows, plural, one {# more row} other {# more rows}} and \
{columns, plural, one {# more column} other {# more columns}} than SFE shows here.`,
                { rows, columns },
            ),
        );
    } else if (rows) {
        parts.push(
            icu($localize`This sheet has {rows, plural, one {# more row} other {# more rows}} than SFE shows here.`, {
                rows,
            }),
        );
    } else if (columns) {
        parts.push(
            icu(
                $localize`This sheet has {columns, plural, one {# more column} other {# more columns}} than SFE \
shows here.`,
                { columns },
            ),
        );
    }
    if (sheetsLeft) {
        parts.push(
            icu(
                $localize`The spreadsheet has {sheets, plural, one {# more sheet} other {# more sheets}} than SFE \
shows here.`,
                { sheets: sheetsLeft },
            ),
        );
    }
    if (!parts.length) return '';
    parts.push($localize`Download the spreadsheet to see all of it.`);
    return parts.join(' ');
}

import { LibraryItem } from '../../core/models/models';
import { extensionOf } from '../file-extension';

/*
 * Office documents (agents/docs/features/office-previews.md). Kept in step with the server's `OfficeFormats`: those
 * whose thumbnail the server takes from the picture saved in them.
 */

/** Word documents: shown in the viewer (docx-preview, in a chunk of its own). */
export const WORD_EXTENSIONS: ReadonlySet<string> = new Set(['docx', 'docm']);

/**
 * Spreadsheets: shown in the viewer (SheetJS CE, vendored, in a chunk of its own). Excel's binary formats (`xls`,
 * `xlsb`) have no thumbnail on the server.
 */
export const SPREADSHEET_EXTENSIONS: ReadonlySet<string> = new Set(['xlsx', 'xlsm', 'xlsb', 'xls', 'ods']);

/** Spreadsheets whose thumbnail the server takes from the picture saved in them (zip packages). */
const SPREADSHEET_THUMBNAIL_EXTENSIONS: ReadonlySet<string> = new Set(['xlsx', 'xlsm', 'ods']);

/** The other office documents: shown by the thumbnail their program saved in them. */
export const THUMBNAIL_ONLY_EXTENSIONS: ReadonlySet<string> = new Set(['pptx', 'pptm', 'odt', 'odp']);

/** A Word document, shown as it reads. */
export function isWordDocument(item: LibraryItem): boolean {
    return item.kind === 'file' && WORD_EXTENSIONS.has(extensionOf(item));
}

/** A spreadsheet, shown as its sheets read. */
export function isSpreadsheet(item: LibraryItem): boolean {
    return item.kind === 'file' && SPREADSHEET_EXTENSIONS.has(extensionOf(item));
}

/** Another office document, shown by its thumbnail. */
export function isThumbnailOnlyDocument(item: LibraryItem): boolean {
    return item.kind === 'file' && THUMBNAIL_ONLY_EXTENSIONS.has(extensionOf(item));
}

/** An office document: the server may have a thumbnail of it (the picture its program saved in it). */
export function isOfficeDocument(item: LibraryItem): boolean {
    return (
        isWordDocument(item) ||
        isThumbnailOnlyDocument(item) ||
        (item.kind === 'file' && SPREADSHEET_THUMBNAIL_EXTENSIONS.has(extensionOf(item)))
    );
}

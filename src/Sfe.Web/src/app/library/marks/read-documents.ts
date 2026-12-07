import { LibraryItem } from '../../core/models/models';
import { extensionOf } from '../../formats/file-extension';
import { COMIC_EXTENSIONS } from '../../formats/comic/comic-files';

/**
 * A document whose reading the account keeps on the same rows as what it plays (watched-and-resume.md, the server's
 * `PlaybackRules.IsDocument`): a PDF or a comic book, whose position is its page and length its pages, or an EPUB
 * book, whose position is the percentage read (of `BOOK_LENGTH`) and its place a CFI.
 */
export type ReadDocument = 'pdf' | 'comic' | 'book';

/** The length a book's reports give: its position is a percentage. */
export const BOOK_LENGTH = 100;

/** The kind of document `item` is, or null for any other file (and folders). */
export function readDocument(item: LibraryItem | null | undefined): ReadDocument | null {
    if (!item || item.kind !== 'file') return null;
    const extension = extensionOf(item);
    if (COMIC_EXTENSIONS.has(extension)) return 'comic';
    return extension === 'pdf' ? 'pdf' : extension === 'epub' ? 'book' : null;
}

/**
 * A document is read once its last page is reached, or the end of a book's last section (the server's
 * `PlaybackRules.IsRead`).
 */
export function isRead(position: number, length: number | null): boolean {
    return !!length && length > 0 && position >= length;
}

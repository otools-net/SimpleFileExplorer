import { LibraryItem } from '../../core/models/models';
import { exploresArchives } from '../archive-files';
import { extensionOf } from '../file-extension';

/*
 * Comic books (agents/docs/features/comic-reader.md). Kept in step with the server's `ComicFormats`. This file is in
 * the initial bundle (formats.ts): it stays small.
 */

/** Archives of pictures read as comics: zip, 7z, rar and tar underneath. */
export const COMIC_EXTENSIONS: ReadonlySet<string> = new Set(['cbz', 'cb7', 'cbr', 'cbt']);

/** A comic book SFE reads (the library explores archives: the reader lists its pages the same way). */
export function isComic(item: LibraryItem): boolean {
    return item.kind === 'file' && exploresArchives() && COMIC_EXTENSIONS.has(extensionOf(item));
}

import { ApiError } from '../core/api/api-error';
import { LibraryItem } from '../core/models/models';
import { FileSource } from '../formats/file-source';
import { FileFormat, formatOf } from '../formats/formats';
import { decodeSharedText, SHARED_TEXT_MAX_BYTES } from './share-text-file';
import { SharedApi } from './shared-api';

/** The formats guests always see: the server sends these to be shown (`raw` without `download`), never counted. */
const SHOWN_FORMATS: ReadonlySet<string> = new Set(['image', 'video', 'audio']);

/**
 * The formats that read a file the server answers as a download (PDF, Markdown, JSON, CSV…): shown only when the
 * share allows downloads, and each reading counts as one (A1.2's rule, agents/docs/features/public-shares.md).
 */
const DOWNLOADED_FORMATS: ReadonlySet<string> = new Set(['text', 'prose', 'markdown', 'json', 'csv', 'pdf']);

/** Plain text the server sends to be shown (`text/plain`): readable in a share that doesn't allow downloads. */
const PLAIN_TEXT: ReadonlySet<string> = new Set(['txt']);

/**
 * How a guest's viewer shows `item`, or null when it doesn't (no viewer, or one that needs the library's routes:
 * EPUB, Flash, archives, subtitles).
 */
export function guestFormatOf(item: LibraryItem, allowDownload: boolean): FileFormat | null {
    const format = formatOf(item);
    if (!format) return null;
    if (SHOWN_FORMATS.has(format.id)) return format;
    if (!DOWNLOADED_FORMATS.has(format.id)) return null;
    const plain = (format.id === 'text' || format.id === 'prose') && PLAIN_TEXT.has(item.extension ?? '');
    return allowDownload || plain ? format : null;
}

/** What a guest's file source needs: the share, and whether it gives downloads now. */
export interface SharedFiles {
    readonly api: SharedApi;
    /** The share's id (its routes are `shared/{id}/…`). */
    id(): number;
    /** The share allows downloads and has some left. */
    canDownload(): boolean;
}

/**
 * Where the format views read a shared file (`FILE_SOURCE`): through the share's `raw` route, whole, read only. A
 * document's relative links lead to the share's files.
 */
export function sharedFileSource(files: SharedFiles, item: LibraryItem): FileSource {
    const raw = (path: string) => files.api.raw(files.id(), path);
    return {
        library: false,
        textFile: async (shown, signal) => {
            if ((shown.size ?? 0) > SHARED_TEXT_MAX_BYTES)
                throw new ApiError(413, $localize`This file is too large to be shown here.`, null, 'too-large');
            return decodeSharedText(await files.api.bytes(raw(shown.path), signal), shown.modified);
        },
        original: (shown) => raw(shown.path),
        download: (shown) => (files.canDownload() ? files.api.raw(files.id(), shown.path, true) : null),
        documents: {
            path: item.path,
            links: { file: raw, view: raw, folder: raw, viewable: () => false },
        },
    };
}

import { ApiError } from '../core/api/api-error';
import { LibraryItem } from '../core/models/models';
import { FileSource } from '../formats/file-source';
import { FileFormat, formatOf } from '../formats/formats';
import { decodeSharedText, SHARED_TEXT_MAX_BYTES } from './share-text-file';
import { SharedApi } from './shared-api';

/**
 * The formats guests see, whatever the share's options: the server sends pictures, videos, audio and the documents
 * these views read (`raw` without `download`), and reading them never counts as a download. EPUB books read their
 * own route (`shared/{id}/epub/…`).
 */
const GUEST_FORMATS: ReadonlySet<string> = new Set([
    'image',
    'video',
    'audio',
    'text',
    'prose',
    'markdown',
    'json',
    'csv',
    'pdf',
    'epub',
]);

/**
 * How a guest's viewer shows `item`, or null when it doesn't (no viewer, or one that needs the library's routes:
 * archives, Flash, subtitles; those are only downloaded).
 */
export function guestFormatOf(item: LibraryItem): FileFormat | null {
    const format = formatOf(item);
    return format && GUEST_FORMATS.has(format.id) ? format : null;
}

/** What a guest's file source needs: the share, and whether it gives downloads now. */
export interface SharedFiles {
    readonly api: SharedApi;
    /** The share's id (its routes are `shared/{id}/…`). */
    id(): number;
    /** The share allows downloads and has some left. */
    canDownload(): boolean;
    /** The pass the page holds now: a number that changes each time the link is opened again. */
    pass(): number;
    /**
     * A picture, video or sound asked with `pass` failed to load: whether the pass has ended since and the link was
     * opened again (the file is asked again then). It may only be a file the browser can't show.
     */
    renewed(pass: number): Promise<boolean>;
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
            return decodeSharedText(await readBytes(files, raw(shown.path), signal), shown.modified);
        },
        original: (shown) => raw(shown.path),
        book: (shown) => new URL(files.api.book(files.id(), shown.path), document.baseURI).href,
        download: (shown) => (files.canDownload() ? files.api.raw(files.id(), shown.path, true) : null),
        documents: {
            path: item.path,
            links: { file: raw, view: raw, folder: raw, viewable: () => false },
        },
    };
}

/** The bytes at `url`; read again once when a 404 was the pass ending (the link opened again then). */
async function readBytes(files: SharedFiles, url: string, signal?: AbortSignal): Promise<ArrayBuffer> {
    const pass = files.pass();
    try {
        return await files.api.bytes(url, signal);
    } catch (error) {
        if (!(error instanceof ApiError) || error.status !== 404 || !(await files.renewed(pass))) throw error;
        return files.api.bytes(url, signal);
    }
}

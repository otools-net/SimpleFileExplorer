import { InjectionToken, signal, Type } from '@angular/core';
import { LibraryItem } from '../core/models/models';
import { isContainer, isExplorable } from './archive-files';
import { extensionOf } from './file-extension';
import { isProseFile, isTextFile } from './text-files';
import { isSpreadsheet, isThumbnailOnlyDocument, isWordDocument } from './office/office-files';
import { isModel } from './model/model-files';
import { isDesignFile } from './design/design-files';
import { isPlaylist } from './playlist/playlist-files';
import { isComic } from './comic/comic-files';

export { extensionOf } from './file-extension';
export {
    isProseFile,
    isTextFile,
    PROSE_EXTENSIONS,
    PROSE_NAMES,
    setTextExtensions,
    TEXT_EXTENSIONS,
    TEXT_NAMES,
} from './text-files';
export { CONTAINER_EXTENSIONS, isContainer, isExplorable, isExtractable, setArchives } from './archive-files';

/** The viewer's own markup for media: those formats keep it. */
export type BuiltinView = 'image' | 'video' | 'audio';

/**
 * A kind of file the web client shows (agents/docs/development/file-viewers-plan.md). Adding a format is one entry in
 * `FORMATS` and a component loaded on demand: this file is in the initial bundle, so it stays small.
 */
export interface FileFormat {
    readonly id: string;
    /** What the status bar and menus call it. */
    readonly label: string;
    /** Several formats match a file: the highest priority wins (markdown above plain text). */
    readonly priority: number;
    matches(item: LibraryItem): boolean;
    readonly view: { readonly builtin: BuiltinView } | { readonly load: () => Promise<Type<unknown>> };
    /** The reading preferences it uses: code (monospace, no wrap) or prose (wrapped, width-limited). */
    readonly profile?: 'code' | 'prose';
    /** It has a page of its own (`view?path=`): what "open in a new tab" opens, rather than the raw file. */
    readonly page?: boolean;
    /** Its view edits the file (Edit in the item menu, `edit` input); others only show it. */
    readonly edits?: boolean;
}

/**
 * What a format component may ask of the place showing it (the viewer, or a page of its own). The component takes the
 * inputs `item`, `format` and `edit` (opened ready to be changed: a format that doesn't edit ignores it).
 */
export interface FileViewHost {
    readonly place: 'viewer' | 'page';
    /** The session may use `right` on the file shown. */
    can(right: string): boolean;
    /**
     * Shows another file in its place (a link of a document, a copy just saved; `edit`: ready to be changed); absent:
     * the link is followed.
     */
    open?(item: LibraryItem, options?: { edit?: boolean }): void;
    /**
     * Registers what to ask before the file shown is left (unsaved changes): `canLeave` answers whether it may be,
     * asking the person when needed. Returns the way to take it back.
     */
    guard?(canLeave: () => boolean): () => void;
}

export const FILE_VIEW_HOST = new InjectionToken<FileViewHost>('FILE_VIEW_HOST');

export const IMAGE_FORMAT: FileFormat = {
    id: 'image',
    label: $localize`:a kind of file:Picture`,
    priority: 0,
    matches: (item) => item.kind === 'image',
    view: { builtin: 'image' },
};
export const VIDEO_FORMAT: FileFormat = {
    id: 'video',
    label: $localize`:a kind of file:Video`,
    priority: 0,
    matches: (item) => item.kind === 'video',
    view: { builtin: 'video' },
};
export const AUDIO_FORMAT: FileFormat = {
    id: 'audio',
    label: $localize`:a kind of file:Audio`,
    priority: 0,
    matches: (item) => item.kind === 'audio',
    view: { builtin: 'audio' },
};

const textView = { load: () => import('./text/text-view.component').then((m) => m.TextViewComponent) };

export const TEXT_FORMAT: FileFormat = {
    id: 'text',
    label: $localize`:a kind of file:Text`,
    priority: 10,
    matches: isTextFile,
    view: textView,
    profile: 'code',
    page: true,
    edits: true,
};

export const PROSE_FORMAT: FileFormat = {
    id: 'prose',
    label: $localize`:a kind of file:Text`,
    priority: 11,
    matches: isProseFile,
    view: textView,
    profile: 'prose',
    page: true,
    edits: true,
};

/** Markdown: read rendered (with its source a click away). */
export const MARKDOWN_EXTENSIONS: ReadonlySet<string> = new Set(['md', 'markdown', 'mdown', 'mkd', 'mkdn']);

export const MARKDOWN_FORMAT: FileFormat = {
    id: 'markdown',
    label: $localize`:a kind of file:Markdown`,
    priority: 20,
    matches: (item) => item.kind === 'file' && MARKDOWN_EXTENSIONS.has(extensionOf(item)),
    view: { load: () => import('./markdown/markdown-view.component').then((m) => m.MarkdownViewComponent) },
    profile: 'prose',
    page: true,
    edits: true,
};

/**
 * JSON: a tree of its members (with its source a click away). Not JSON5 (unquoted keys) nor JSON Lines (logs, read and
 * followed as text).
 */
export const JSON_EXTENSIONS: ReadonlySet<string> = new Set([
    'json',
    'jsonc',
    'geojson',
    'topojson',
    'webmanifest',
    'har',
]);

export const JSON_FORMAT: FileFormat = {
    id: 'json',
    label: $localize`:a kind of file:JSON`,
    priority: 20,
    matches: (item) => item.kind === 'file' && JSON_EXTENSIONS.has(extensionOf(item)),
    view: { load: () => import('./json/json-view.component').then((m) => m.JsonViewComponent) },
    profile: 'code',
    page: true,
    edits: true,
};

/** Tables: comma (or semicolon) separated, tab separated, pipe separated. */
export const CSV_EXTENSIONS: ReadonlySet<string> = new Set(['csv', 'tsv', 'psv']);

export const CSV_FORMAT: FileFormat = {
    id: 'csv',
    label: $localize`:a kind of file:Table`,
    priority: 20,
    matches: (item) => item.kind === 'file' && CSV_EXTENSIONS.has(extensionOf(item)),
    view: { load: () => import('./csv/csv-view.component').then((m) => m.CsvViewComponent) },
    profile: 'code',
    page: true,
    edits: true,
};

/** Subtitles: SubRip and WebVTT (SSA / ASS stay text). */
export const SUBTITLE_EXTENSIONS: ReadonlySet<string> = new Set(['srt', 'vtt']);

export const SUBTITLES_FORMAT: FileFormat = {
    id: 'subtitles',
    label: $localize`:a kind of file:Subtitles`,
    priority: 20,
    matches: (item) => item.kind === 'file' && SUBTITLE_EXTENSIONS.has(extensionOf(item)),
    view: { load: () => import('./subtitles/subtitles-view.component').then((m) => m.SubtitlesViewComponent) },
    profile: 'code',
    page: true,
    edits: true,
};

/** PDF documents: read (pdf.js, bundled), not edited. */
export const PDF_FORMAT: FileFormat = {
    id: 'pdf',
    label: $localize`:a kind of file:PDF`,
    priority: 20,
    matches: (item) => item.kind === 'file' && extensionOf(item) === 'pdf',
    view: { load: () => import('./pdf/pdf-view.component').then((m) => m.PdfViewComponent) },
    page: true,
};

/** EPUB books: read page by page, two pages side by side or scrolled (epub.js), not edited. */
export const EPUB_FORMAT: FileFormat = {
    id: 'epub',
    label: $localize`:a kind of file:Book`,
    priority: 20,
    matches: (item) => item.kind === 'file' && extensionOf(item) === 'epub',
    view: { load: () => import('./epub/epub-view.component').then((m) => m.EpubViewComponent) },
    profile: 'prose',
    page: true,
};

/** The library plays Flash movies (`Player:Flash`, `config.flash`): a signal, so that listings follow. */
const flashMovies = signal(false);

/** Takes from the library's config whether it plays Flash movies. */
export function setFlashMovies(enabled: boolean | null | undefined): void {
    flashMovies.set(enabled === true);
}

/** Flash movies and games: played by Ruffle in a frame of no origin, when the library plays them. */
export const FLASH_FORMAT: FileFormat = {
    id: 'flash',
    label: $localize`:a kind of file:Flash`,
    priority: 20,
    matches: (item) => item.kind === 'file' && extensionOf(item) === 'swf' && flashMovies(),
    view: { load: () => import('./flash/flash-view.component').then((m) => m.FlashViewComponent) },
    page: true,
};

/** Archives (zip, 7z, rar, tars): their folders and files, explored without unpacking them. */
export const ARCHIVE_FORMAT: FileFormat = {
    id: 'archive',
    label: $localize`:a kind of file:Archive`,
    priority: 20,
    matches: isExplorable,
    view: { load: () => import('./archive/archive-view.component').then((m) => m.ArchiveViewComponent) },
    page: true,
};

/** Word documents: read as their pages look (docx-preview, in a chunk of its own), not edited. */
export const WORD_FORMAT: FileFormat = {
    id: 'word',
    label: $localize`:a kind of file:Word document`,
    priority: 20,
    matches: isWordDocument,
    view: { load: () => import('./office/word-view.component').then((m) => m.WordViewComponent) },
    page: true,
};

/** Spreadsheets: their sheets as tables of the values saved (SheetJS CE, in a chunk of its own), not edited. */
export const SPREADSHEET_FORMAT: FileFormat = {
    id: 'spreadsheet',
    label: $localize`:a kind of file:Spreadsheet`,
    priority: 20,
    matches: isSpreadsheet,
    view: { load: () => import('./office/spreadsheet-view.component').then((m) => m.SpreadsheetViewComponent) },
    page: true,
};

/** Presentations and OpenDocument texts: shown by the thumbnail their program saved in them. */
export const OFFICE_FORMAT: FileFormat = {
    id: 'office',
    label: $localize`:a kind of file:Office document`,
    priority: 20,
    matches: isThumbnailOnlyDocument,
    view: {
        load: () => import('./office/office-thumbnail-view.component').then((m) => m.OfficeThumbnailViewComponent),
    },
    page: true,
};

/** Photoshop, Illustrator and EPS files: shown by the picture the server takes out of them, not edited. */
export const DESIGN_FORMAT: FileFormat = {
    id: 'design',
    label: $localize`:a kind of file:Design file`,
    priority: 20,
    matches: isDesignFile,
    view: { load: () => import('./design/design-view.component').then((m) => m.DesignViewComponent) },
    page: true,
};

/** 3D models (glTF, GLB, STL, OBJ): turned and zoomed (three.js, in a chunk of its own), not edited. */
export const MODEL_FORMAT: FileFormat = {
    id: 'model',
    label: $localize`:a kind of file:3D model`,
    priority: 20,
    matches: isModel,
    view: { load: () => import('./model/model-view.component').then((m) => m.ModelViewComponent) },
    page: true,
};

/** Playlists (M3U, M3U8): their tracks, played by the music player (playlists.md); "Open as text" edits them. */
export const PLAYLIST_FORMAT: FileFormat = {
    id: 'playlist',
    label: $localize`:a kind of file:Playlist`,
    priority: 20,
    matches: isPlaylist,
    view: { load: () => import('./playlist/playlist-view.component').then((m) => m.PlaylistViewComponent) },
    page: true,
};

/**
 * Comic books (CBZ, CB7, CBR, CBT) and folders of pictures read as one: page by page, two pages side by side or
 * scrolled, left to right or right to left (comic-reader.md).
 */
export const COMIC_FORMAT: FileFormat = {
    id: 'comic',
    label: $localize`:a kind of file:Comic book`,
    priority: 20,
    matches: isComic,
    view: { load: () => import('./comic/comic-view.component').then((m) => m.ComicViewComponent) },
    page: true,
};

/** Only `PLACE_FORMATS` open: a connection is listed. */
const placeFormatsOnly = signal(false);

/** Limits the formats to `PLACE_FORMATS` while a connection is listed. */
export function setPlaceFormatsOnly(only: boolean): void {
    placeFormatsOnly.set(only);
}

/** Every format, any order (the priority decides). */
export const FORMATS: readonly FileFormat[] = [
    IMAGE_FORMAT,
    VIDEO_FORMAT,
    AUDIO_FORMAT,
    TEXT_FORMAT,
    PROSE_FORMAT,
    MARKDOWN_FORMAT,
    JSON_FORMAT,
    CSV_FORMAT,
    SUBTITLES_FORMAT,
    PDF_FORMAT,
    EPUB_FORMAT,
    FLASH_FORMAT,
    ARCHIVE_FORMAT,
    WORD_FORMAT,
    SPREADSHEET_FORMAT,
    OFFICE_FORMAT,
    DESIGN_FORMAT,
    MODEL_FORMAT,
    PLAYLIST_FORMAT,
    COMIC_FORMAT,
];

/**
 * A connection's files: no EPUB, Flash, archive, comic or playlist reader (they read the file through the library's
 * routes), no office or design file's picture (the server makes none of a connection's files).
 */
const PLACE_FORMATS = FORMATS.filter(
    (format) =>
        ![
            EPUB_FORMAT,
            FLASH_FORMAT,
            ARCHIVE_FORMAT,
            OFFICE_FORMAT,
            DESIGN_FORMAT,
            PLAYLIST_FORMAT,
            COMIC_FORMAT,
        ].includes(format),
);

/**
 * How `item` is shown, or null when it isn't (downloaded, or opened in a tab). `asText` shows any file as text
 * ("Open as text"): the server refuses what isn't; `asArchive` a container as an archive ("Open as archive");
 * `asComic` a folder of the library as a comic book, its pictures as its pages ("Read as a comic").
 */
export function formatOf(
    item: LibraryItem | null | undefined,
    options?: { asText?: boolean; asArchive?: boolean; asComic?: boolean },
): FileFormat | null {
    if (!item) return null;
    const placeOnly = placeFormatsOnly();
    if (item.kind === 'directory') return options?.asComic && !placeOnly ? COMIC_FORMAT : null;
    if (options?.asArchive && !placeOnly && isContainer(item)) return ARCHIVE_FORMAT;
    if (options?.asText && isPlaylist(item)) return TEXT_FORMAT;
    let best: FileFormat | null = null;
    for (const format of placeOnly ? PLACE_FORMATS : FORMATS) {
        if ((best === null || format.priority > best.priority) && format.matches(item)) best = format;
    }
    return best ?? (options?.asText && item.kind === 'file' ? TEXT_FORMAT : null);
}

/** The file has a viewer: a click opens it there and it is among the files the viewer steps through. */
export function isViewable(item: LibraryItem): boolean {
    return formatOf(item) !== null;
}

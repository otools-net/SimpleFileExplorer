import { signal } from '@angular/core';
import { LibraryItem } from '../core/models/models';
import { extensionOf } from './file-extension';

/**
 * Which archives the library explores (`config.archives`; null: none, without the right to view files or from an
 * older server): a signal, so that listings follow.
 */
const archiveSettings = signal<{ maxCompressedTarMegabytes: number } | null>(null);

/** Takes the library's archive settings from its config (null: archives not explored). */
export function setArchives(settings: { maxCompressedTarMegabytes: number } | null | undefined): void {
    archiveSettings.set(settings ?? null);
}

/** The library explores archives (`config.archives`): comics are read through the same routes. */
export function exploresArchives(): boolean {
    return archiveSettings() !== null;
}

/** Archives explored by their name; compressed tars (no list of entries: listing one decompresses it) up to a size. */
const ARCHIVE_SUFFIXES: readonly string[] = ['.zip', '.7z', '.rar', '.tar'];
const COMPRESSED_TAR_SUFFIXES: readonly string[] = ['.tar.gz', '.tgz', '.tar.bz2', '.tbz2', '.tbz', '.tar.xz', '.txz'];

/**
 * The archive viewer is offered for `item` (agents/docs/features/archive-viewer.md): the server's rule
 * (`ArchiveFormats.IsExplorable`), from the listing alone. Never for one file compressed alone (`.gz`, `.xz`), nor a
 * compressed tar over the library's size; the server checks the bytes (a renamed file answers `not-explorable`).
 */
export function isExplorable(item: LibraryItem): boolean {
    const settings = archiveSettings();
    if (!settings || item.kind !== 'file') return false;
    const name = item.name.toLowerCase();
    const longer = (suffix: string) => name.endsWith(suffix) && name.length > suffix.length;
    if (COMPRESSED_TAR_SUFFIXES.some(longer))
        return item.size === null || item.size <= settings.maxCompressedTarMegabytes * 1024 * 1024;
    return ARCHIVE_SUFFIXES.some(longer);
}

/** One file compressed alone: extracted, never explored. */
const SINGLE_SUFFIXES: readonly string[] = ['.gz', '.bz2', '.xz'];

/**
 * `item` may be extracted (by its name: the server reads its bytes): every archive explored, compressed tars of any
 * size, and one file compressed alone. Not without `config.archives` (an older server).
 */
export function isExtractable(item: LibraryItem): boolean {
    if (!archiveSettings() || item.kind !== 'file') return false;
    const name = item.name.toLowerCase();
    const longer = (suffix: string) => name.endsWith(suffix) && name.length > suffix.length;
    return [...ARCHIVE_SUFFIXES, ...COMPRESSED_TAR_SUFFIXES, ...SINGLE_SUFFIXES].some(longer);
}

/**
 * Files that are archives underneath (zips mostly: comics, books, office documents, packages) but keep their own
 * viewer or none: "Open as archive" explores them. The server reads the bytes, whatever the name.
 */
export const CONTAINER_EXTENSIONS: ReadonlySet<string> = new Set([
    'cbz',
    'cbr',
    'cb7',
    'cbt',
    'epub',
    'docx',
    'xlsx',
    'pptx',
    'docm',
    'xlsm',
    'pptm',
    'odt',
    'ods',
    'odp',
    'odg',
    'vsdx',
    'jar',
    'war',
    'ear',
    'apk',
    'aab',
    'aar',
    'ipa',
    'xpi',
    'crx',
    'vsix',
    'nupkg',
    'snupkg',
    'whl',
    'appx',
    'msix',
    'kmz',
    '3mf',
    'sketch',
]);

/** `item` may be opened as an archive ("Open as archive"): a container by its name, not shown as an archive already. */
export function isContainer(item: LibraryItem): boolean {
    return (
        item.kind === 'file' &&
        archiveSettings() !== null &&
        CONTAINER_EXTENSIONS.has(extensionOf(item)) &&
        !isExplorable(item)
    );
}

import { API_BASE } from '../../core/api/api.service';
import { ArchiveItem } from '../../core/models/archive.models';
import { LibraryItem } from '../../core/models/models';
import { pathToken } from '../../core/paths';
import { extensionOf, FileFormat, formatOf } from '../formats';
import { Media } from './archive-view.models';

/**
 * The formats an entry is shown with in place (read only, read whole); others open in a tab (videos, audio) or
 * download.
 */
const IN_PLACE: ReadonlySet<string> = new Set(['text', 'prose', 'markdown', 'json', 'csv', 'subtitles', 'pdf']);

/**
 * The address of an entry's data in the archive at `archivePath`: inline in a tab for what the browser shows safely,
 * else (or `download`) a download; `unlock` sent when the archive was unlocked.
 */
export function entryUrl(archivePath: string, entry: ArchiveItem, download: boolean, unlock: string | null): string {
    const query = new URLSearchParams();
    if (download) query.set('download', 'true');
    if (unlock) query.set('unlock', unlock);
    const search = query.toString();
    const which =
        entry.id > 0
            ? `${entry.id}/${encodeURIComponent(entry.name)}`
            : `at/${(entry.at ?? '').split('/').map(encodeURIComponent).join('/')}`;
    return `${API_BASE}files/explore/entry/${pathToken(archivePath)}/${which}${search ? '?' + search : ''}`;
}

/** The icon of a row: a folder, a link out, or a file by the kind its extension says. */
export function entryIcon(entry: ArchiveItem): string {
    if (entry.kind === 'folder') return 'folder';
    if (entry.kind !== 'file') return 'external';
    const extension = entry.name.slice(entry.name.lastIndexOf('.') + 1).toLowerCase();
    if (['jpg', 'jpeg', 'png', 'gif', 'webp', 'avif', 'bmp'].includes(extension)) return 'image';
    if (['mp4', 'webm', 'mkv', 'mov', 'avi'].includes(extension)) return 'video';
    if (['mp3', 'flac', 'ogg', 'wav', 'm4a', 'opus'].includes(extension)) return 'audio';
    return 'file';
}

/**
 * A result's folder, short: deep down, its last two folders ("…/Day 2/Notes"); the title has it whole. At the top of
 * the archive, the archive's name.
 */
export function entryWhere(entry: ArchiveItem, archiveName: string): string {
    const parts = entry.where ? entry.where.split('/') : [];
    if (parts.length === 0) return archiveName;
    return parts.length > 3 ? `…/${parts.slice(-2).join('/')}` : entry.where!;
}

/**
 * The entry as the format views take it: its own path (positions remembered per entry), read through `FILE_SOURCE`.
 */
export function entryItem(archivePath: string, entry: ArchiveItem): LibraryItem {
    const name = entry.name;
    const extension = extensionOf({ name } as LibraryItem);
    return {
        name,
        path: `${archivePath}#${entry.id > 0 ? entry.id : `at:${entry.at}`}`,
        kind: entry.media ?? 'file',
        extension: extension ? `.${extension}` : null,
        size: entry.size,
        modified: entry.modified,
    };
}

/** A file of the archive known by its path only (a link of a document): found by the server from it. */
export function linkedEntry(path: string): ArchiveItem {
    return {
        kind: 'file',
        id: 0,
        name: path.slice(path.lastIndexOf('/') + 1),
        size: 0,
        packed: 0,
        modified: null,
        encrypted: false,
        at: path,
    };
}

/**
 * How a file that can be read is shown in place: a picture, a video (seeking in it when the zip stores it), audio, a
 * format (text, PDF…), or null (a new tab, a download).
 */
export function filePlace(archivePath: string, entry: ArchiveItem): FileFormat | Media | null {
    if (entry.media) return entry.media === 'image' ? 'picture' : entry.media;
    const format = formatOf(entryItem(archivePath, entry));
    return format && IN_PLACE.has(format.id) ? format : null;
}

/**
 * A row's path in the archive: its folder's (`listingPath` for a folder's rows, a result's `where` when whole while
 * `searching`) and its name; null when unknown.
 */
export function entryPath(entry: ArchiveItem, searching: boolean, listingPath: string | null): string | null {
    if (entry.at !== undefined) return entry.at;
    const folder = searching ? wholeWhere(entry) : listingPath;
    if (folder === null) return null;
    return folder ? `${folder}/${entry.name}` : entry.name;
}

/** A result's folder when the server gave it whole (a deep one's is shortened, starting with "…"); else null. */
function wholeWhere(entry: ArchiveItem): string | null {
    return entry.where?.startsWith('…') ? null : (entry.where ?? null);
}

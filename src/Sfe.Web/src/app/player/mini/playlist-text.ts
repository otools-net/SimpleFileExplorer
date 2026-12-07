import { LibraryItem } from '../../core/models/models';

/** The ending of the playlists SFE writes: M3U8, read as UTF-8 by every player. */
export const PLAYLIST_EXTENSION = '.m3u8';

/**
 * The playlist of `items`, to be saved in the folder `folder` (agents/docs/features/playlists.md): `#EXTM3U`, then for
 * each file an `#EXTINF` line (its seconds, -1 when not known, and "artist - title" from its tags, else its name) and
 * its path from that folder, with `/`. Relative paths keep working when the folders are moved together or copied to
 * another computer.
 */
export function playlistText(items: readonly LibraryItem[], folder: string): string {
    const lines = ['#EXTM3U'];
    for (const item of items) {
        const seconds = item.duration && item.duration > 0 ? Math.round(item.duration) : -1;
        lines.push(`#EXTINF:${seconds},${oneLine(entryTitle(item))}`, relativePath(folder, item.path));
    }
    return lines.join('\n') + '\n';
}

/** "Artist - Title" from the file's tags; its name without its ending when they don't give both. */
export function entryTitle(item: LibraryItem): string {
    const music = item.music;
    const artist = music?.artist ?? music?.albumArtist;
    if (artist && music?.title) return `${artist} - ${music.title}`;
    if (music?.title) return music.title;
    const dot = item.name.lastIndexOf('.');
    return dot > 0 ? item.name.slice(0, dot) : item.name;
}

/** The path of `path` seen from the folder `folder` (both from the library's root): `../Rock/Song.mp3`. */
export function relativePath(folder: string, path: string): string {
    const from = folder.split('/').filter(Boolean);
    const to = path.split('/').filter(Boolean);
    let same = 0;
    while (same < from.length && same < to.length - 1 && from[same] === to[same]) same++;
    return [...from.slice(same).map(() => '..'), ...to.slice(same)].join('/');
}

/** A name the user typed, made a playlist's: its ending added when missing. */
export function playlistName(name: string): string {
    const trimmed = name.trim();
    const lower = trimmed.toLowerCase();
    return lower.endsWith('.m3u8') || lower.endsWith('.m3u') ? trimmed : trimmed + PLAYLIST_EXTENSION;
}

function oneLine(text: string): string {
    return text.replace(/[\r\n]+/g, ' ');
}

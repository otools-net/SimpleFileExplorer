import { LibraryItem } from '../../core/models/models';
import { extensionOf } from '../file-extension';

/** The endings of the playlists SFE reads (M3U, and M3U8 in UTF-8). */
export const PLAYLIST_EXTENSIONS: ReadonlySet<string> = new Set(['m3u', 'm3u8']);

/** A playlist file (playlists.md): opened as its list of tracks, played by the music player. */
export function isPlaylist(item: LibraryItem): boolean {
    return item.kind === 'file' && PLAYLIST_EXTENSIONS.has(extensionOf(item));
}

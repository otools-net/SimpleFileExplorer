import { LibraryItem } from '../../core/models/models';

/** A playlist file of the library (`GET files/playlist`), its entries in their order. */
export interface PlaylistView {
    path: string;
    entries: PlaylistEntry[];
    /** The playlist has more entries than the server answers. */
    truncated: boolean;
}

/**
 * One entry: `found` (a file the session may open, `item`), `missing` (nothing it may open there) or `web` (a web
 * address, never followed: SFE plays nothing from the network).
 */
export interface PlaylistEntry {
    /** The entry as the playlist writes it. */
    text: string;
    /** The title of its `#EXTINF` line. */
    title: string | null;
    duration: number | null;
    state: 'found' | 'missing' | 'web';
    item: LibraryItem | null;
}

import { LibraryItem } from '../../core/models/models';
import { isPartial } from '../../files/partial-files';

/** A file the music player plays: an audio file not being written. In the first download (the menus ask it). */
export function isPlayable(item: LibraryItem): boolean {
    return item.kind === 'audio' && !isPartial(item);
}

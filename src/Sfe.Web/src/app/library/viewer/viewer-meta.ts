import { ConfigService } from '../../core/config.service';
import { formatDate, formatSize, joinParts } from '../../core/format';
import { LibraryItem } from '../../core/models/models';
import { ListingStore } from '../listing.store';

/**
 * The line under the name of the file shown: its place among the files the viewer steps through ("3 / 40+": more
 * pages to load), its resolution, its duration, its size, its date and its folder. `index` is -1 for a file the viewer
 * doesn't step through (opened as text): no place then.
 */
export function viewerMeta(item: LibraryItem, index: number, store: ListingStore, config: ConfigService): string {
    const position = index < 0 ? null : `${index + 1} / ${store.viewable().length}${store.hasMore() ? '+' : ''}`;
    return joinParts(
        [
            position,
            config.resolution(item),
            config.duration(item),
            formatSize(item.size),
            formatDate(item.modified),
            item.directory,
        ],
        '  ·  ',
    );
}

/**
 * Plays `item`, a video, in a window of its own from `seconds`. False when the browser blocked the pop-up: the video
 * goes on playing in the viewer then.
 */
export function popOutVideo(item: LibraryItem, seconds: number, config: ConfigService): boolean {
    const width = Math.min(1280, Math.round(screen.availWidth * 0.8));
    const height = Math.min(Math.round((width * 9) / 16), Math.round(screen.availHeight * 0.8));
    const opened = window.open(
        config.links.player(item.path, seconds),
        '_blank',
        `popup,width=${width},height=${height}`,
    );
    return Boolean(opened);
}

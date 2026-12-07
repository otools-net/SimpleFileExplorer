import { inject, Injectable, signal } from '@angular/core';
import { ConfigService, withVersion } from '../../core/config.service';
import { LibraryItem } from '../../core/models/models';
import { isConvertedPicture } from '../../core/picture-formats';
import { hasDesignThumbnail } from '../../formats/design/design-files';
import { isOfficeDocument } from '../../formats/office/office-files';
import { COMIC_EXTENSIONS } from '../../formats/comic/comic-files';
import { extensionOf } from '../../formats/file-extension';

/**
 * Previews of the listed files (thumbnails or originals), and the tile shapes learned from them: a tile is as wide
 * as its preview at the row height (see styles/items.css).
 */
@Injectable({ providedIn: 'root' })
export class PreviewsService {
    private readonly config = inject(ConfigService);
    /** Preview shape (width / height) by path, learned as previews load. */
    private readonly ratios = new Map<string, number>();
    private guessFrame = 0;

    /**
     * The typical preview shape of the listed files (geometric mean of the known ones, learned or indexed): tiles of
     * unknown shape take it, and it sets the row height of the justified layouts.
     */
    readonly ratioGuess = signal<number | null>(null);

    /**
     * The sources of a preview, tried in turn. Images use the original first, with the thumbnail as the fallback for
     * formats the browser can't show (e.g. TIFF). Large images only use their thumbnail: a folder of 20 MB photos
     * would otherwise download gigabytes. `original`: images use the original whatever their size (the one-per-row
     * view with `config.singleViewOriginals`, where a thumbnail would be blown up).
     */
    sources(item: LibraryItem, original = false): string[] {
        const config = this.config.value;
        const urls = this.config.links;
        const thumbnail = config.features.thumbnails ? urls.thumbnail(item.path) : null;
        // HEIC and RAW pictures: the server's JPEG stands for the file (`isConvertedPicture`).
        const picture = isConvertedPicture(item) ? urls.picture(item.path) : urls.file(item.path);
        const sources =
            item.kind === 'image'
                ? (this.config.isLargeImage(item) || isConvertedPicture(item)) && !original
                    ? [thumbnail]
                    : [picture, thumbnail]
                : item.kind === 'video' || (hasPictureInside(item) && !this.config.place())
                  ? [thumbnail]
                  : [];
        return sources.filter((source): source is string => Boolean(source)).map((source) => withVersion(source, item));
    }

    /** Known from an earlier render (other layout, back navigation): sized right away instead of on load. */
    knownRatio(path: string): number | null {
        return this.ratios.get(path) ?? null;
    }

    /**
     * The shape a file's tile takes before its preview loads: learned from an earlier render, else the file's own
     * width and height from the index (oriented as shown: EXIF and video rotations swap them), so the rows are laid
     * out right at once instead of re-packing as previews arrive (a tap then lands on another item).
     */
    shapeOf(item: LibraryItem): number | null {
        const indexed = item.width && item.height ? item.width / item.height : null;
        // An audio file's thumbnail is square: its cover (most are), else its waveform, made square for that.
        return this.ratios.get(item.path) ?? indexed ?? (item.kind === 'audio' ? 1 : null);
    }

    learn(path: string, ratio: number): void {
        this.ratios.set(path, ratio);
    }

    /** Works out `ratioGuess` for `items` on the next frame (once for a burst of loads). */
    scheduleGuess(items: () => LibraryItem[]): void {
        cancelAnimationFrame(this.guessFrame);
        this.guessFrame = requestAnimationFrame(() => {
            let sum = 0;
            let count = 0;
            for (const item of items()) {
                const ratio = this.shapeOf(item);
                if (ratio) {
                    sum += Math.log(Math.min(Math.max(ratio, 0.25), 4)); // a panorama shouldn't skew the rows
                    count++;
                }
            }
            this.ratioGuess.set(count ? Number(Math.exp(sum / count).toFixed(3)) : null);
        });
    }
}

/**
 * An office document, a design file, a comic book or an audio file: the server may take a thumbnail out of it (a
 * comic's first page, an audio file's cover, else its waveform), not on a connection.
 */
function hasPictureInside(item: LibraryItem): boolean {
    const comic = item.kind === 'file' && COMIC_EXTENSIONS.has(extensionOf(item));
    return item.kind === 'audio' || isOfficeDocument(item) || hasDesignThumbnail(item) || comic;
}

import { computed, Signal } from '@angular/core';
import { ConfigService, withVersion } from '../../core/config.service';
import { LibraryItem } from '../../core/models/models';
import { FileFormat } from '../../formats/formats';
import { isConvertedPicture, isRawPicture } from '../../core/picture-formats';

/** The file the viewer shows, as `ViewerLinks` reads it. */
export interface ShownFile {
    item: Signal<LibraryItem | null>;
    format: Signal<FileFormat | null>;
    /** Opened as an archive (its viewer's page says so too). */
    asArchive(): boolean;
}

/** The addresses of the file the viewer shows: its page, the picture and its thumbnail. */
export class ViewerLinks {
    /** "Open in new tab": the file itself, or its viewer's page for formats that have one. */
    readonly fileUrl = computed(() => {
        const item = this.shown.item();
        if (!item) return null;
        const urls = this.config.links;
        if (!this.shown.format()?.page || this.config.place()) return urls.file(item.path); // a connection's: no page
        return this.shown.asArchive() ? `${urls.view(item.path)}&asArchive=1` : urls.view(item.path);
    });
    /** The picture shown and its thumbnail, marked with its time: one saved over (the picture editor) shows again. */
    readonly pictureUrls = computed(() => {
        const item = this.shown.item();
        const urls = this.config.urls();
        if (!item || !urls) return { file: null, thumbnail: null };
        const picture = isConvertedPicture(item) ? urls.picture(item.path) : urls.file(item.path);
        return { file: withVersion(picture, item), thumbnail: withVersion(urls.thumbnail(item.path), item) };
    });
    /** A camera RAW file, shown through its JPEG preview: marked "RAW" by its name. */
    readonly raw = computed(() => {
        const item = this.shown.item();
        return item ? isRawPicture(item) : false;
    });
    /** A picture the editor can open: not a HEIC or RAW one, which the browser can't draw. */
    readonly editablePicture = computed(() => {
        const item = this.shown.item();
        return item?.kind === 'image' && !isConvertedPicture(item);
    });
    /** The item can be opened in the external player (videos and audio, when the server has one for this session). */
    readonly external = computed(() => {
        const kind = this.shown.item()?.kind;
        return Boolean((kind === 'video' || kind === 'audio') && this.config.urls()?.externalName);
    });

    constructor(
        private readonly config: ConfigService,
        private readonly shown: ShownFile,
    ) {}

    /**
     * How the viewer shows the picture `item`: a large one, and a HEIC or RAW one while the server makes its picture,
     * shows its thumbnail first (`large`); `picture` is the address of what it shows then.
     */
    progressive(item: LibraryItem): [large: boolean, picture: () => string] {
        const converted = isConvertedPicture(item);
        const links = this.config.links;
        return [
            this.config.isLargeImage(item) || converted,
            () => (converted ? links.picture(item.path) : links.file(item.path)),
        ];
    }

    /**
     * What the viewer loads to show the picture `item`: a large one's thumbnail first, then the picture itself (the
     * server's JPEG of a HEIC or RAW picture).
     */
    pictureLoads(item: LibraryItem): string[] {
        const urls = this.config.urls();
        if (!urls) return [];
        const converted = isConvertedPicture(item);
        const file = withVersion(converted ? urls.picture(item.path) : urls.file(item.path), item);
        const large = this.config.isLargeImage(item) || converted;
        return large ? [withVersion(urls.thumbnail(item.path), item), file] : [file];
    }
}

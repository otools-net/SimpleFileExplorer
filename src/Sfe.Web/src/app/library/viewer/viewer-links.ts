import { computed, Signal } from '@angular/core';
import { ConfigService, withVersion } from '../../core/config.service';
import { LibraryItem } from '../../core/models/models';
import { FileFormat } from '../../formats/formats';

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
        return item && urls
            ? { file: withVersion(urls.file(item.path), item), thumbnail: withVersion(urls.thumbnail(item.path), item) }
            : { file: null, thumbnail: null };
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

    /** What the viewer loads to show the picture `item`: a large one's thumbnail first, then the picture itself. */
    pictureLoads(item: LibraryItem): string[] {
        const urls = this.config.urls();
        if (!urls) return [];
        const file = withVersion(urls.file(item.path), item);
        return this.config.isLargeImage(item) ? [withVersion(urls.thumbnail(item.path), item), file] : [file];
    }
}

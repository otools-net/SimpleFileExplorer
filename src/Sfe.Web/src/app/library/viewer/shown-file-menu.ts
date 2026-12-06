import { computed, Signal } from '@angular/core';
import { LibraryItem } from '../../core/models/models';
import { MenuEntry, MenuTarget } from '../../menus/context-menu';
import type { AudioPlayerComponent } from '../../player/audio-player.component';
import type { VideoPlayerComponent } from '../../player/video-player.component';
import { readDocument } from '../marks/read-documents';
import { storedResumeEntry } from '../../player/playback/resume-choice';
import { ViewerMenu } from './viewer-menu';

/** What the menu of the file shown reads of the viewer (`ViewerComponent`), and what its entries run there. */
export interface ShownFileMenuHost {
    item: Signal<LibraryItem | null>;
    /** The viewer's own markup shown (`image`, `video`...); null for a format with a component. */
    builtin: Signal<string | null>;
    player: Signal<VideoPlayerComponent | undefined>;
    audio: Signal<AudioPlayerComponent | undefined>;
    /** The ⋮ of the bar. */
    button(): HTMLElement | undefined;
    zoomed(): boolean;
    zoomable(): boolean;
    external(): boolean;
    fileUrl: Signal<string | null>;
    zoomIn(): void;
    zoomOut(): void;
    popOut(): void;
    /** A slideshow is on. */
    slideshow: Signal<boolean>;
    toggleSlideshow(): void;
    /** Closes the viewer; false when the file shown has changes the person keeps. */
    close(): boolean;
}

/**
 * The menu of the file shown (the ⋮ of the bar, a right click on the stage): what the viewer does with it (zoom, a
 * window of its own, links...), then the item menu of the file, as the listing has it.
 * Made by `ViewerComponent`; its entries come from `ViewerMenu`.
 */
export class ShownFileMenu {
    readonly target = computed((): MenuTarget | null => {
        const item = this.host.item();
        return item
            ? { kind: 'file', key: `viewer:${item.path}`, name: item.name, item, entries: () => this.entries() }
            : null;
    });
    /** A right click on a picture, a video or an audio file: the same menu. Documents (text, PDF...) keep theirs. */
    readonly stageTarget = computed(() => {
        const builtin = this.host.builtin();
        return builtin === 'image' || builtin === 'video' || builtin === 'audio' ? this.target() : null;
    });
    readonly isOpen = computed(() => this.menu.isOpen(this.target()));
    readonly entries = computed((): MenuEntry[] => {
        const host = this.host;
        const item = host.item();
        if (!item) return [];
        return this.menu.entries({
            item,
            playerEntries:
                item.kind === 'video'
                    ? (host.player()?.menuEntries() ?? [])
                    : item.kind === 'audio'
                      ? (host.audio()?.menuEntries() ?? [])
                      : readDocument(item)
                        ? [storedResumeEntry()]
                        : [],
            zoomed: host.zoomed(),
            zoomable: host.zoomable(),
            playing: Boolean(host.player()),
            external: host.external(),
            fileUrl: host.fileUrl(),
            zoomIn: () => host.zoomIn(),
            zoomOut: () => host.zoomOut(),
            popOut: () => host.popOut(),
            slideshow: host.slideshow(),
            toggleSlideshow: () => host.toggleSlideshow(),
            copyTimeLink: () => void this.copyTimeLink(),
            openExternal: () => this.openExternal(),
            close: () => host.close(),
        });
    });

    constructor(
        private readonly menu: ViewerMenu,
        private readonly host: ShownFileMenuHost,
    ) {}

    /** The ⋮ of the bar: opens the menu under it, or closes it. */
    toggle(): void {
        const target = this.target();
        const button = this.host.button();
        if (target && button) this.menu.toggle(target, button);
    }

    /** The viewer's menu closes with the file it was for. */
    close(): void {
        if (this.isOpen()) this.menu.close();
    }

    private openExternal(): void {
        const item = this.host.item();
        if (item) this.menu.openExternal(item);
    }

    /** The address of the player page playing the video shown from where it is now. */
    private async copyTimeLink(): Promise<void> {
        const item = this.host.item();
        if (!item) return;
        await this.menu.copyTimeLink(item, Math.floor(this.host.player()?.currentTime() ?? 0));
    }
}

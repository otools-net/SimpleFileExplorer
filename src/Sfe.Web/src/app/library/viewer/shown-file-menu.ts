import { computed, Signal } from '@angular/core';
import { LibraryItem } from '../../core/models/models';
import { MenuEntry, MenuTarget } from '../../menus/context-menu';
import { VideoPlayerComponent } from '../../player/video-player.component';
import { ViewerMenu } from './viewer-menu';

/** What the menu of the file shown reads of the viewer (`ViewerComponent`), and what its entries run there. */
export interface ShownFileMenuHost {
    item: Signal<LibraryItem | null>;
    /** The viewer's own markup shown (`image`, `video`...); null for a format with a component. */
    builtin: Signal<string | null>;
    player: Signal<VideoPlayerComponent | undefined>;
    /** The ⋮ of the bar. */
    button(): HTMLElement | undefined;
    zoomed(): boolean;
    zoomable(): boolean;
    editable(): boolean;
    external(): boolean;
    fileUrl: Signal<string | null>;
    downloadUrl: Signal<string | null>;
    can(right: string): boolean;
    zoomIn(): void;
    zoomOut(): void;
    edit(): void;
    popOut(): void;
}

/**
 * The menu of the file shown (the ⋮ of the bar, a right click on the stage): what the viewer does with it (zoom,
 * edit, a window of its own, links...), then what the item menu has that leaves it shown (copies, properties).
 * Made by `ViewerComponent`; its entries come from `ViewerMenu`.
 */
export class ShownFileMenu {
    readonly target = computed((): MenuTarget | null => {
        const item = this.host.item();
        return item
            ? { kind: 'file', key: `viewer:${item.path}`, name: item.name, item, entries: () => this.entries() }
            : null;
    });
    /** A right click on a picture or a video: the same menu. Documents (text, PDF, EPUB...) keep the browser's. */
    readonly stageTarget = computed(() => {
        const builtin = this.host.builtin();
        return builtin === 'image' || builtin === 'video' ? this.target() : null;
    });
    readonly isOpen = computed(() => this.menu.isOpen(this.target()));
    readonly entries = computed((): MenuEntry[] => {
        const host = this.host;
        const item = host.item();
        if (!item) return [];
        return this.menu.entries({
            item,
            playerEntries: item.kind === 'video' ? (host.player()?.menuEntries() ?? []) : [],
            zoomed: host.zoomed(),
            zoomable: host.zoomable(),
            editable: host.editable(),
            playing: Boolean(host.player()),
            external: host.external(),
            fileUrl: host.fileUrl(),
            downloadUrl: host.downloadUrl(),
            canDownload: host.can('files.download'),
            zoomIn: () => host.zoomIn(),
            zoomOut: () => host.zoomOut(),
            edit: () => host.edit(),
            copyPath: () => this.copyPath(),
            popOut: () => host.popOut(),
            copyTimeLink: () => void this.copyTimeLink(),
            openExternal: () => this.openExternal(),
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

    private copyPath(): void {
        const item = this.host.item();
        if (item) this.menu.copyPath(item);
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

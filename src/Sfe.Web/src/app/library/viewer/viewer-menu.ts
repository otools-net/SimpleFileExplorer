import { inject, Injectable } from '@angular/core';
import { ConfigService } from '../../core/config.service';
import { copyText } from '../../core/copy-path.service';
import { LibraryItem } from '../../core/models/models';
import { ToastService } from '../../core/feedback/toast.service';
import { ItemMenu } from '../../files/commands/item-menu';
import { ContextMenu, MenuEntry, MenuTarget } from '../../menus/context-menu';
import { videoLinkTexts as links } from '../../player/player-texts';

/** What the viewer's menu reads of the file shown and the viewer (ViewerComponent), and what its entries run. */
export interface ViewerMenuSource {
    item: LibraryItem;
    /** A video's or an audio file's player controls, first in the menu. */
    playerEntries: MenuEntry[];
    zoomed: boolean;
    zoomable: boolean;
    /** The video's player is shown (its time can be linked). */
    playing: boolean;
    /** It can be opened in the external player. */
    external: boolean;
    /** "Open in new tab": its viewer's page as it is opened (as an archive...), or the file itself. */
    fileUrl: string | null;
    zoomIn(): void;
    zoomOut(): void;
    popOut(): void;
    /** A slideshow is on. */
    slideshow: boolean;
    toggleSlideshow(): void;
    copyTimeLink(): void;
    openExternal(): void;
    /** Closes the viewer, before an entry that shows something else in its place (the file in its folder). */
    close(): boolean;
}

/** Entries of the item menu that the viewer leaves out: the file is open already. */
const HIDDEN = new Set(['open']);
/** Entries of the item menu that show the listing: the viewer closes first. */
const LEAVE_VIEWER = new Set(['openFolder']);
/**
 * The keys of the item menu's entries that the viewer handles too (viewer-keys.ts, viewer-item-keys.ts); the others'
 * keys are left out.
 */
const VIEWER_KEYS: Readonly<Record<string, string>> = {
    editPicture: 'E',
    tags: 'T',
    cut: 'Ctrl+X',
    copy: 'Ctrl+C',
    rename: 'F2',
    delete: 'Del',
    properties: 'Alt+Enter',
};

/**
 * The menu of the file shown in the viewer (its ⋮, a right click on the stage): what the viewer does with it (the
 * player, zoom, a window of its own, links), then the item menu of the file alone, as the listing has it (rename,
 * delete, move… with the same groups and greyed entries); and what the viewer's own entries do with the clipboard and
 * the external player.
 */
@Injectable({ providedIn: 'root' })
export class ViewerMenu {
    private readonly config = inject(ConfigService);
    private readonly toasts = inject(ToastService);
    private readonly contextMenu = inject(ContextMenu);
    private readonly itemMenu = inject(ItemMenu);
    private readonly urls = this.config.urls;

    /** Whether the menu open now is the one of `target`. */
    isOpen(target: MenuTarget | null): boolean {
        return this.contextMenu.open()?.target.key === target?.key;
    }

    toggle(target: MenuTarget, button: HTMLElement): void {
        this.contextMenu.toggle(target, button);
    }

    close(): void {
        this.contextMenu.close();
    }

    entries(viewer: ViewerMenuSource): MenuEntry[] {
        const item = viewer.item;
        // A video or an audio file: the player's controls first, then what the viewer does with the file.
        const own: MenuEntry[] = [...viewer.playerEntries, ...this.zoomEntries(viewer), ...this.videoEntries(viewer)];
        own.push(this.slideshowEntry(viewer));
        // The file alone, not the listing's selection.
        const itemEntries = this.itemMenu
            .entries(item, true)
            .filter((entry) => !HIDDEN.has(entry.id))
            .map((entry) => this.inViewer(entry, viewer));
        return [...own.map((entry) => ({ ...entry, group: 'view' })), ...itemEntries];
    }

    /** Copies the address of the player page playing `item` from `seconds`. */
    async copyTimeLink(item: LibraryItem, seconds: number): Promise<void> {
        try {
            await copyText(new URL(this.config.links.player(item.path, seconds), document.baseURI).href);
            this.toasts.show($localize`Link copied.`);
        } catch {
            this.toasts.show($localize`Could not copy the link.`, { level: 'error' });
        }
    }

    openExternal(item: LibraryItem): void {
        this.config.openExternal(item.path).catch((error: Error) =>
            this.toasts.error(
                $localize`Could not open “${item.name}:name:” in ${this.urls()?.externalName}:player:: \
${error.message}:reason:`,
            ),
        );
    }

    /** An item menu's entry as the viewer shows it: the viewer's keys only, and closing first where it must. */
    private inViewer(entry: MenuEntry, viewer: ViewerMenuSource): MenuEntry {
        const shown: MenuEntry = { ...entry, shortcut: VIEWER_KEYS[entry.id] };
        if (entry.id === 'newTab' && viewer.fileUrl) shown.href = viewer.fileUrl;
        if (LEAVE_VIEWER.has(entry.id) && entry.run) {
            const run = entry.run;
            shown.run = () => {
                if (viewer.close()) run();
            };
        }
        if (entry.submenu) {
            const submenu = entry.submenu;
            shown.submenu = () => submenu().map((inner) => this.inViewer(inner, viewer));
        }
        return shown;
    }

    /** Actual size or fit to the screen. */
    private zoomEntries(viewer: ViewerMenuSource): MenuEntry[] {
        if (viewer.zoomed)
            return [
                {
                    id: 'fit',
                    label: $localize`Fit to the screen`,
                    icon: 'zoom-out',
                    shortcut: 'Z',
                    title: $localize`Make the picture fit the screen. Z or a click on the picture does it too.`,
                    run: () => viewer.zoomOut(),
                },
            ];
        if (viewer.zoomable)
            return [
                {
                    id: 'actualSize',
                    label: $localize`Actual size`,
                    icon: 'zoom-in',
                    shortcut: 'Z',
                    title: $localize`Show the picture at its actual size (100%). \
Z or a click on the picture does it too.`,
                    run: () => viewer.zoomIn(),
                },
            ];
        return [];
    }

    /** Slideshow, or Stop the slideshow while it is on. */
    private slideshowEntry(viewer: ViewerMenuSource): MenuEntry {
        if (viewer.slideshow)
            return {
                id: 'slideshow',
                label: $localize`Stop the slideshow`,
                icon: 'slideshow',
                shortcut: 'P',
                title: $localize`Stop the slideshow (P or Esc). The viewer stays on this file.`,
                run: () => viewer.toggleSlideshow(),
            };
        return {
            id: 'slideshow',
            label: $localize`Slideshow`,
            icon: 'slideshow',
            shortcut: 'P',
            title: $localize`Show the pictures of this listing one after another, from this one (P).`,
            run: () => viewer.toggleSlideshow(),
        };
    }

    /** A window of its own, a link to where it is now, the external player. */
    private videoEntries(viewer: ViewerMenuSource): MenuEntry[] {
        const entries: MenuEntry[] = [];
        if (viewer.item.kind === 'video')
            entries.push({
                id: 'popOut',
                label: $localize`Open in a new window`,
                icon: 'window',
                shortcut: 'W',
                title: $localize`Play the video in a window of its own, from where it is now (W).`,
                run: () => viewer.popOut(),
            });
        if (viewer.item.kind === 'video' && viewer.playing)
            entries.push({
                id: 'copyTimeLink',
                label: links.copyTimeLink(),
                icon: 'clock',
                title: links.copyTimeLinkHint(),
                run: () => viewer.copyTimeLink(),
            });
        if (viewer.external)
            entries.push({
                id: 'external',
                label: links.external(this.urls()?.externalName),
                icon: 'play',
                title: links.externalHint(this.urls()?.externalName),
                run: () => viewer.openExternal(),
            });
        return entries;
    }
}

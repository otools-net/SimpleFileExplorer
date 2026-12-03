import { inject, Injectable } from '@angular/core';
import { ConfigService } from '../../core/config.service';
import { copyText, CopyPathService } from '../../core/copy-path.service';
import { LibraryItem } from '../../core/models/models';
import { ToastService } from '../../core/feedback/toast.service';
import { ItemMenu } from '../../files/commands/item-menu';
import { ContextMenu, MenuEntry, MenuTarget } from '../../menus/context-menu';
import { videoLinkTexts as links } from '../../player/player-texts';
import { QuickLinksService } from '../quick-links/quick-links.service';

/** What the viewer's menu reads of the file shown and the viewer (ViewerComponent), and what its entries run. */
export interface ViewerMenuSource {
    item: LibraryItem;
    /** A video's player controls, first in the menu. */
    playerEntries: MenuEntry[];
    zoomed: boolean;
    zoomable: boolean;
    editable: boolean;
    /** The video's player is shown (its time can be linked). */
    playing: boolean;
    /** It can be opened in the external player. */
    external: boolean;
    fileUrl: string | null;
    downloadUrl: string | null;
    canDownload: boolean;
    zoomIn(): void;
    zoomOut(): void;
    edit(): void;
    copyPath(): void;
    popOut(): void;
    copyTimeLink(): void;
    openExternal(): void;
}

/**
 * The menu of the file shown in the viewer (its ⋮, a right click on the stage): what the viewer does with it (zoom,
 * edit, a window of its own, links...), then what the item menu has that leaves it shown (copies, properties); and
 * what its entries do with the clipboard, the quick links and the external player.
 */
@Injectable({ providedIn: 'root' })
export class ViewerMenu {
    private readonly config = inject(ConfigService);
    private readonly toasts = inject(ToastService);
    private readonly copyPaths = inject(CopyPathService);
    private readonly quickLinks = inject(QuickLinksService);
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
        // A video: the player's controls first (a right click on it), then what the viewer does with the file.
        const entries: MenuEntry[] = item.kind === 'video' ? [...viewer.playerEntries] : [];
        entries.push(...this.pictureEntries(viewer));
        if (this.quickLinks.addable()) entries.push(this.quickLinkEntry(item));
        if (this.copyPaths.enabled())
            entries.push({
                id: 'copyPath',
                label: $localize`Copy full path`,
                icon: 'copy',
                title: $localize`Copy where it is on the server.`,
                run: () => viewer.copyPath(),
            });
        entries.push(...this.videoEntries(viewer), ...this.openEntries(viewer));
        // Not what would change or take away the file shown (rename, delete, move): the viewer doesn't follow them.
        const kept = new Set(['copy', 'copyTo', 'properties']);
        // Their keys are the listing's (Ctrl+C, Alt+Enter), not the viewer's; its menu has no groups.
        entries.push(
            ...this.itemMenu
                .entries(item, true)
                .filter((entry) => kept.has(entry.id))
                .map((entry) => ({ ...entry, shortcut: undefined, group: undefined })),
        );
        return entries;
    }

    copyPath(item: LibraryItem): void {
        void this.copyPaths.copy(item.path);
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

    /** Actual size or fit to the screen, and the editor. */
    private pictureEntries(viewer: ViewerMenuSource): MenuEntry[] {
        const entries: MenuEntry[] = [];
        if (viewer.zoomed)
            entries.push({
                id: 'fit',
                label: $localize`Fit to the screen`,
                icon: 'zoom-out',
                shortcut: 'Z',
                title: $localize`Make the picture fit the screen. Z or a click on the picture does it too.`,
                run: () => viewer.zoomOut(),
            });
        else if (viewer.zoomable)
            entries.push({
                id: 'actualSize',
                label: $localize`Actual size`,
                icon: 'zoom-in',
                shortcut: 'Z',
                title: $localize`Show the picture at its actual size (100%). Z or a click on the picture does it too.`,
                run: () => viewer.zoomIn(),
            });
        if (viewer.editable)
            entries.push({
                id: 'crop',
                label: $localize`Crop…`,
                icon: 'crop',
                shortcut: 'E',
                title: $localize`Open the picture in the editor to crop it, then save it (E).`,
                run: () => viewer.edit(),
            });
        return entries;
    }

    private quickLinkEntry(item: LibraryItem): MenuEntry {
        const pinned = this.quickLinks.paths().has(item.path);
        return {
            id: 'quickLink',
            label: pinned ? $localize`Remove from quick links` : $localize`Add to quick links`,
            icon: 'pin',
            title: pinned
                ? $localize`Take “${item.name}:name:” out of your quick links.`
                : $localize`Show “${item.name}:name:” in your quick links, in the sidebar.`,
            run: () => void this.quickLinks.toggle(item.path),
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

    /** A tab of its own, and the download. */
    private openEntries(viewer: ViewerMenuSource): MenuEntry[] {
        const entries: MenuEntry[] = [
            {
                id: 'newTab',
                label: $localize`Open in new tab`,
                icon: 'external',
                title: $localize`Open “${viewer.item.name}:name:” in a tab of its own.`,
                href: viewer.fileUrl ?? undefined,
                newTab: true,
            },
        ];
        if (viewer.canDownload)
            entries.push({
                id: 'download',
                label: $localize`Download`,
                icon: 'download',
                title: $localize`Save this file to this device.`,
                href: viewer.downloadUrl ?? undefined,
            });
        return entries;
    }
}

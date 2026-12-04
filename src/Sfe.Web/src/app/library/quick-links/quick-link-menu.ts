import { inject, Injectable } from '@angular/core';
import { CopyPathService } from '../../core/copy-path.service';
import { LibraryItem } from '../../core/models/models';
import { MenuEntry, MenuTarget } from '../../menus/context-menu';
import { Dialogs } from '../dialogs.service';
import { FolderMenu } from '../folder-menu';
import { ItemActions } from '../items/item-actions.service';
import { QuickLink } from '../library.models';
import { ListingStore } from '../listing.store';
import { SidebarService } from '../sidebar/sidebar.service';
import { isSearchLink, linkKey, QuickLinksService } from './quick-links.service';
import { SearchLinkMenu } from './search-link-menu';

/** Removing a link never touches the folder or file it leads to: the hint says so. */
export function removeTitle(link: QuickLink): string {
    if (isSearchLink(link)) return $localize`Take the search “${link.name}:name:” out of the quick links.`;
    return link.kind === 'directory'
        ? $localize`Take “${link.name}:name:” out of the quick links. The folder stays where it is.`
        : $localize`Take “${link.name}:name:” out of the quick links. The file stays where it is.`;
}

/**
 * The menu of a quick link (QuickLinksComponent): its folder's or file's entries (when it is still there), then
 * moving it in the list and taking it out.
 */
@Injectable({ providedIn: 'root' })
export class QuickLinkMenu {
    private readonly links = inject(QuickLinksService);
    private readonly store = inject(ListingStore);
    private readonly sidebar = inject(SidebarService);
    private readonly folders = inject(FolderMenu);
    private readonly actions = inject(ItemActions);
    private readonly copyPaths = inject(CopyPathService);
    private readonly dialogs = inject(Dialogs);
    private readonly searches = inject(SearchLinkMenu);

    target(link: QuickLink, index: number): MenuTarget {
        return {
            kind: link.kind === 'directory' ? 'folderLink' : 'fileLink',
            key: `quickLink:${linkKey(link)}`,
            name: link.name,
            entries: () => [
                ...(link.exists || isSearchLink(link) ? this.targetEntries(link) : []),
                ...this.listEntries(link, index),
            ],
        };
    }

    private targetEntries(link: QuickLink): MenuEntry[] {
        if (isSearchLink(link)) return this.searches.entries(link);
        return link.kind === 'directory' ? this.folderEntries(link) : this.fileEntries(link);
    }

    /** The folder's own entries, but its quick link; Open also closes the sidebar laid over the page. */
    private folderEntries(link: QuickLink): MenuEntry[] {
        return this.folders
            .linkEntries(link.path)
            .filter((entry) => entry.id !== 'quickLink')
            .map((entry) =>
                entry.id === 'open'
                    ? {
                          ...entry,
                          run: () => {
                              this.sidebar.closeIfOverlay();
                              entry.run?.();
                          },
                      }
                    : entry,
            );
    }

    private fileEntries(link: QuickLink): MenuEntry[] {
        const item: LibraryItem = {
            name: link.name,
            path: link.path,
            kind: link.kind,
            extension: link.extension,
            size: null,
            modified: null,
        };
        const entries: MenuEntry[] = [
            {
                id: 'open',
                label: $localize`Show in its folder`,
                icon: 'folder',
                title: $localize`List the folder “${link.name}:name:” is in, and show it there.`,
                run: () => {
                    this.sidebar.closeIfOverlay();
                    this.store.reveal(link.path);
                },
            },
            {
                id: 'newTab',
                label: $localize`Open in new tab`,
                icon: 'external',
                title: $localize`Open “${link.name}:name:” in a tab of its own.`,
                href: this.actions.fileUrl(item),
                newTab: true,
            },
        ];
        if (this.copyPaths.enabled())
            entries.push({
                id: 'copyPath',
                label: $localize`Copy full path`,
                icon: 'copy',
                title: $localize`Copy where it is on the server.`,
                run: () => void this.copyPaths.copy(link.path),
            });
        if (this.dialogs.properties())
            entries.push({
                id: 'properties',
                label: $localize`Properties`,
                icon: 'info',
                title: $localize`Show its size, its dates and what the index knows of it.`,
                run: () => void this.dialogs.properties()?.open(item),
            });
        return entries;
    }

    private listEntries(link: QuickLink, index: number): MenuEntry[] {
        const entries: MenuEntry[] = [];
        if (index > 0)
            entries.push({
                id: 'moveUp',
                label: $localize`Move up`,
                icon: 'up',
                title: $localize`Move “${link.name}:name:” up in the quick links.`,
                run: () => void this.links.move(linkKey(link), index - 1),
            });
        if (index < this.links.links().length - 1)
            entries.push({
                id: 'moveDown',
                label: $localize`Move down`,
                icon: 'down',
                title: $localize`Move “${link.name}:name:” down in the quick links.`,
                run: () => void this.links.move(linkKey(link), index + 2),
            });
        entries.push({
            id: 'remove',
            label: $localize`Remove from quick links`,
            icon: 'close',
            title: removeTitle(link),
            run: () => void this.links.remove(linkKey(link)),
        });
        return entries;
    }
}

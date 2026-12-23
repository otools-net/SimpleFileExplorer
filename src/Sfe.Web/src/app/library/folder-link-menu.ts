import { inject, Injectable } from '@angular/core';
import { Router } from '@angular/router';
import { ConfigService } from '../core/config.service';
import { LibraryItem } from '../core/models/models';
import { baseName } from '../core/paths';
import { Rights } from '../core/rights';
import { FileTransfers, pasteTitle } from '../files/transfers/file-transfers';
import { ItemCommands } from '../files/commands/item-commands';
import { MenuEntry, MenuTarget } from '../menus/context-menu';
import { ShareCommands } from '../sharing/share-commands';
import { Dialogs } from './dialogs.service';
import { ListingStore } from './listing.store';

/**
 * The entries of a folder known by its path (FolderMenu): the menu of a link to it, opening it, pasting into it, what
 * it shares with listed items and its properties.
 */
/** The groups of the entries that a folder shares with listed items, when not `organise`. */
const SHARED_GROUPS: Partial<Record<string, string>> = { playFolder: 'view', copyPath: 'save' };

@Injectable({ providedIn: 'root' })
export class FolderLinkMenu {
    private readonly store = inject(ListingStore);
    private readonly dialogs = inject(Dialogs);
    private readonly config = inject(ConfigService);
    private readonly transfers = inject(FileTransfers);
    private readonly commands = inject(ItemCommands);
    private readonly router = inject(Router);
    private readonly sharing = inject(ShareCommands);

    /** The folder at `path`, as an item (Properties, the menu's title). */
    folderItem(path: string): LibraryItem {
        return {
            name: baseName(path) || this.config.config()?.rootName || '',
            path,
            kind: 'directory',
            extension: null,
            size: null,
            modified: null,
        };
    }

    /**
     * The menu of a link to a folder that isn't listed (breadcrumbs, nearby folders, a search result's folder): only
     * its path is known, so no entry that needs the folder's own rules (the server still checks a paste).
     */
    linkTarget(path: string): MenuTarget {
        return {
            kind: 'folderLink',
            key: `folderLink:${path}`,
            name: this.folderItem(path).name,
            entries: () => this.linkEntries(path),
        };
    }

    /** Opening the folder a job puts things into (an upload, a move or copy): here, or in a new tab. */
    targetEntries(path: string): MenuEntry[] {
        return this.linkEntries(path)
            .filter((entry) => entry.id === 'open' || entry.id === 'newTab')
            .map((entry) => ({
                ...entry,
                id: entry.id === 'open' ? 'openTarget' : 'targetNewTab',
                label: entry.id === 'open' ? $localize`Open the folder` : $localize`Open the folder in new tab`,
            }));
    }

    linkEntries(path: string): MenuEntry[] {
        const name = this.folderItem(path).name;
        const params = this.store.browseParams(path);
        const entries: MenuEntry[] = [
            {
                id: 'open',
                label: $localize`Open`,
                icon: 'folder',
                title: $localize`Open the folder “${name}:name:”.`,
                run: () => void this.router.navigate(['/'], { queryParams: params }),
                group: 'open',
            },
            {
                id: 'newTab',
                label: $localize`Open in new tab`,
                icon: 'external',
                title: $localize`Open the folder “${name}:name:” in a tab of its own.`,
                href: this.store.pageUrl(params),
                newTab: true,
                group: 'open',
            },
        ];
        const clipboard = this.transfers.clipboard();
        if (clipboard && this.transfers.allows(clipboard.kind))
            entries.push({
                id: 'paste',
                label: $localize`Paste into “${name}:name:”`,
                icon: 'paste',
                title: pasteTitle(clipboard, name),
                run: () => this.transfers.paste(path),
                group: 'clipboard',
            });
        entries.push(...this.shared(path), ...this.properties(path));
        return entries;
    }

    /**
     * What a folder shares with listed items (`ItemCommands`): Play the music in this folder, its quick link, home
     * folder, Folder access…, Copy full path.
     */
    shared(path: string): MenuEntry[] {
        const item = this.folderItem(path);
        const scope = { item, targets: [item] };
        return (['playFolder', 'quickLink', 'homeFolder', 'folderAccess', 'copyPath'] as const).flatMap((id) => {
            const entry = this.commands.entry(id, scope);
            return entry ? [{ ...entry, group: SHARED_GROUPS[id] ?? 'organise' }] : [];
        });
    }

    /** Sharing the folder: a public link to it, when the space allows it (ShareCommands). */
    share(path: string): MenuEntry[] {
        return this.sharing.folderEntry(path);
    }

    /** A folder's properties: its dates and what it holds (no key: Alt+Enter is the selected item's). */
    properties(path: string): MenuEntry[] {
        if (!this.config.can(Rights.browse) || !this.dialogs.properties()) return [];
        return [
            {
                id: 'properties',
                label: $localize`Properties`,
                icon: 'info',
                title: $localize`Show its dates and what it holds.`,
                run: () => void this.dialogs.properties()?.open(this.folderItem(path)),
                group: 'properties',
            },
        ];
    }
}

import { computed, inject, Injectable } from '@angular/core';
import { ConfigService } from '../core/config.service';
import { baseName } from '../core/paths';
import { Rights } from '../core/rights';
import { ItemCommand, ItemCommandId, ItemMenuEntry, ItemScope, namesOf, refused } from '../files/commands/item-scope';
import { MenuEntry } from '../menus/context-menu';
import { Dialogs } from '../library/dialogs.service';
import { ListingStore } from '../library/listing.store';
import { ShareAsk } from './share.models';

/**
 * "Share…" (agents/docs/features/public-shares.md): the entry of listed items for `ItemCommands`, and those of the
 * folder listed, of a search and of a saved search. Hidden while the space's public shares are off, without the right
 * `files.share`, outside the library (a connection, a search everywhere) and until the share dialog is loaded; greyed
 * out where a folder rule doesn't let the account share an item.
 */
@Injectable({ providedIn: 'root' })
export class ShareCommands {
    private readonly config = inject(ConfigService);
    private readonly store = inject(ListingStore);
    private readonly dialogs = inject(Dialogs);

    readonly commands: Partial<Record<ItemCommandId, ItemCommand>> = {
        share: (scope) => this.items(scope),
    };

    /** The space allows links, the session may make them, and the library is listed. */
    readonly available = computed(() => {
        const route = this.store.route();
        return (
            Boolean(this.config.config()?.shares?.on) &&
            this.config.can(Rights.share) &&
            this.config.place() === null &&
            !route.c &&
            !route.all &&
            Boolean(this.dialogs.share())
        );
    });

    /** Opens the share dialog on `ask`. */
    open(ask: ShareAsk): void {
        this.dialogs.share()?.open(ask);
    }

    /** "Share this folder…" of the folder listed (not the library's top: a link never gives all of it). */
    folderEntry(path: string): MenuEntry[] {
        if (!path || !this.available() || !this.store.can(Rights.share)) return [];
        const name = baseName(path);
        return [
            {
                id: 'share',
                label: $localize`Share this folder…`,
                icon: 'share',
                title: $localize`Make a link that lets people without an account see “${name}:name:”.`,
                run: () => this.open({ kind: 'path', path, name, folder: true }),
                group: 'save',
            },
        ];
    }

    /**
     * "Share the results…" of a search (the one listed, or a saved one): its results now, kept as items. Without a
     * name, the search's wording is proposed.
     */
    searchEntry(query: string, folder: string, name?: string): MenuEntry[] {
        if (!query || !this.available()) return [];
        return [
            {
                id: 'share',
                label: $localize`Share the results…`,
                icon: 'share',
                title: $localize`Make a link that lets people without an account see the files that this search \
finds now.`,
                run: () => void this.openSearch(query, folder, name),
                group: 'save',
            },
        ];
    }

    /**
     * Opens the share dialog on a search. Its wording is loaded here, not imported: it brings the whole search
     * explanation (agents/docs/development/bundle-size.md).
     */
    private async openSearch(query: string, folder: string, name: string | undefined): Promise<void> {
        const { searchName } = await import('../library/search-explain/search-explain');
        this.open({ kind: 'query', query, folder, name: name ?? searchName(query) });
    }

    private items(scope: ItemScope): ItemMenuEntry | null {
        if (!this.available()) return null;
        const { item, targets } = scope;
        const entry: ItemMenuEntry = {
            id: 'share',
            label: $localize`Share…`,
            icon: 'share',
            title:
                targets.length > 1
                    ? $localize`Make a link that lets people without an account see the selected items.`
                    : $localize`Make a link that lets people without an account see “${item.name}:name:”.`,
            run: () => this.open(askOf(targets)),
        };
        const allowed = targets.every((target) => this.store.can(Rights.share, target));
        return refused(entry, allowed, 'share', namesOf(scope));
    }
}

/** One item: a share of that file or folder; several: a share of these items, in their order. */
export function askOf(targets: ItemScope['targets']): ShareAsk {
    const items = targets.map((target) => ({
        path: target.path,
        name: target.name,
        folder: target.kind === 'directory',
    }));
    return items.length === 1 ? { kind: 'path', ...items[0] } : { kind: 'items', items };
}

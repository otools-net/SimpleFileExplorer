import { ConfigService } from '../../core/config.service';
import { Rights } from '../../core/rights';
import { MenuEntry } from '../../menus/context-menu';
import { Dialogs } from '../dialogs.service';
import { LibraryRoute } from '../library-route';

/**
 * The search listed can be saved in the quick links: a search of the library (not of a connection, nor everywhere),
 * with the right `account.quickLinks`, once the dialog that names it is there.
 */
export function canSaveSearch(route: LibraryRoute, config: ConfigService, dialogs: Dialogs): boolean {
    return Boolean(route.q && !route.c && !route.all && config.rights().has(Rights.quickLinks) && dialogs.searchLink());
}

/**
 * Asks a name for the search listed (its wording proposed), then saves it in the quick links. The wording is loaded
 * here, not imported: it brings the whole search explanation (agents/docs/development/bundle-size.md).
 */
export async function saveSearch(route: LibraryRoute, dialogs: Dialogs): Promise<void> {
    const { searchName } = await import('../search-explain/search-explain');
    dialogs
        .searchLink()
        ?.save(
            { query: route.q, path: route.path, sort: route.sort || null, descending: route.desc },
            searchName(route.q),
        );
}

/** The entry "Save this search…" of the search's menu; none when it can't be saved. */
export function saveSearchEntry(route: LibraryRoute, config: ConfigService, dialogs: Dialogs): MenuEntry[] {
    if (!canSaveSearch(route, config, dialogs)) return [];
    return [
        {
            id: 'saveSearch',
            label: $localize`Save this search…`,
            icon: 'pin',
            title: $localize`Keep this search in the quick links, under a name that you choose.`,
            run: () => void saveSearch(route, dialogs),
            group: 'save',
        },
    ];
}

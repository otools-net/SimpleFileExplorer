import { MenuTarget } from '../../menus/context-menu';

/** What the menu of a search of the history does with it. */
export interface HistoryEntryActions {
    /** Searches it again in this tab. */
    search: () => void;
    /** The address of its results, for a new tab (read when the menu opens). */
    href: () => string;
    /** Forgets it on this browser. */
    remove: () => void;
}

/** The menu of a search of the history: search it again (here, or in a new tab), or forget it. */
export function historyEntryTarget(query: string, actions: HistoryEntryActions): MenuTarget {
    return {
        kind: 'historyEntry',
        key: `history:${query}`,
        name: query,
        entries: () => [
            {
                id: 'search',
                label: $localize`Search`,
                icon: 'search',
                title: $localize`Search this again.`,
                run: actions.search,
            },
            {
                id: 'newTab',
                label: $localize`Open in new tab`,
                icon: 'external',
                title: $localize`Open this search in a tab of its own.`,
                newTab: true,
                href: actions.href(),
            },
            {
                id: 'remove',
                label: $localize`Remove from the history`,
                icon: 'close',
                title: $localize`Forget this search on this browser.`,
                run: actions.remove,
            },
        ],
    };
}

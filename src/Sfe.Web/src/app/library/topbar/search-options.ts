import { MenuEntry, MenuTarget } from '../../menus/context-menu';
import { filterTerms, readFilters } from '../search-filters/filter-query';

/** What the search box's options button offers, and what each entry does. */
export interface SearchOptions {
    /** The filters of the search shown (`filtersIn`): counted in the Filters entry. */
    filters: number;
    canExplain: boolean;
    explainOpen: boolean;
    canSave: boolean;
    openFilters(): void;
    setExplainOpen(open: boolean): void;
    save(): void;
    openHelp(): void;
}

/** How many filters of the panel (type, date, size, tags…) the search `q` holds; 0 for a query the panel can't read. */
export function filtersIn(q: string): number {
    if (!q.trim()) return 0;
    const read = readFilters(q);
    return read.readable ? filterTerms(read.filters).length : 0;
}

/**
 * The entries of the search box's options button (search-filters.md): the filter panel, the explanation in words, the
 * saving of the search in the quick links and the syntax help. They used to be four buttons in the box.
 */
export function searchOptionEntries(options: SearchOptions): MenuEntry[] {
    const entries: MenuEntry[] = [
        {
            id: 'searchFilters',
            label: options.filters ? $localize`Filters (${options.filters}:count: on)…` : $localize`Filters…`,
            icon: 'filter',
            title: $localize`Filter the search by type, date, size, tags and more, and count what it finds.`,
            run: () => options.openFilters(),
        },
    ];
    if (options.canExplain)
        entries.push({
            id: 'explainSearch',
            label: $localize`Explain this search`,
            icon: 'explain',
            title: options.explainOpen
                ? $localize`Hide the explanation of this search.`
                : $localize`Explain this search in plain words.`,
            checked: options.explainOpen,
            run: () => options.setExplainOpen(!options.explainOpen),
        });
    if (options.canSave)
        entries.push({
            id: 'saveSearch',
            label: $localize`Save this search…`,
            icon: 'pin',
            title: $localize`Save this search in the quick links, under a name that you choose.`,
            run: () => options.save(),
        });
    entries.push({
        id: 'searchSyntax',
        label: $localize`Search syntax`,
        icon: 'help',
        shortcut: '?',
        title: $localize`Show the search syntax and tips.`,
        group: 'help',
        run: () => options.openHelp(),
    });
    return entries;
}

/** The options button's menu, its entries read from `options` each time it opens. */
export function searchOptionsTarget(options: () => SearchOptions): MenuTarget {
    return {
        kind: 'overflow',
        key: 'searchOptions',
        name: $localize`Search options`,
        entries: () => searchOptionEntries(options()),
    };
}

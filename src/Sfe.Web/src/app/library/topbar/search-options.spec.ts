import { filtersIn, SearchOptions, searchOptionEntries } from './search-options';

function options(changes: Partial<SearchOptions> = {}): SearchOptions {
    return {
        filters: 0,
        canExplain: false,
        explainOpen: false,
        canSave: false,
        openFilters: vi.fn(),
        setExplainOpen: vi.fn(),
        save: vi.fn(),
        openHelp: vi.fn(),
        ...changes,
    };
}

describe('search options', () => {
    it('counts the filters of the panel in a search, not its words', () => {
        expect(filtersIn('')).toBe(0);
        expect(filtersIn('holiday')).toBe(0);
        expect(filtersIn('holiday type:image s:>=10mb')).toBe(2);
        // A search the panel can't read (several searches joined by commas) shows no count.
        expect(filtersIn('type:image, type:video')).toBe(0);
    });

    it('offers the filters and the syntax always, the explanation and saving when the search allows them', () => {
        expect(searchOptionEntries(options()).map((entry) => entry.id)).toEqual(['searchFilters', 'searchSyntax']);
        const all = searchOptionEntries(options({ canExplain: true, canSave: true }));
        expect(all.map((entry) => entry.id)).toEqual(['searchFilters', 'explainSearch', 'saveSearch', 'searchSyntax']);
    });

    it('names the count of filters on, checks the explanation while it shows, and runs each action', () => {
        const chosen = options({ filters: 2, canExplain: true, explainOpen: true, canSave: true });
        const [filters, explain, save, syntax] = searchOptionEntries(chosen);
        expect(filters.label).toBe('Filters (2 on)…');
        expect(explain.checked).toBe(true);

        filters.run!();
        explain.run!();
        save.run!();
        syntax.run!();
        expect(chosen.openFilters).toHaveBeenCalled();
        expect(chosen.setExplainOpen).toHaveBeenCalledWith(false);
        expect(chosen.save).toHaveBeenCalled();
        expect(chosen.openHelp).toHaveBeenCalled();
    });
});

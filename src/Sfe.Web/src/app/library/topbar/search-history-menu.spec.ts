import { historyEntryTarget } from './search-history-menu';

describe('historyEntryTarget', () => {
    it('searches again, opens in a new tab at the address read when the menu opens, or forgets', () => {
        const search = vi.fn();
        const remove = vi.fn();
        let address = '/old';
        const target = historyEntryTarget('cats', { search, href: () => address, remove });
        address = '/library?q=cats';

        const entries = target.entries();

        expect(target.key).toBe('history:cats');
        expect(target.name).toBe('cats');
        expect(entries.map((entry) => entry.id)).toEqual(['search', 'newTab', 'remove']);
        expect(entries[1]).toEqual(expect.objectContaining({ newTab: true, href: '/library?q=cats' }));
        entries[0].run?.();
        expect(search).toHaveBeenCalledOnce();
        entries[2].run?.();
        expect(remove).toHaveBeenCalledOnce();
    });
});

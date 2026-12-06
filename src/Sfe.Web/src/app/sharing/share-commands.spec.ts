import { TestBed } from '@angular/core/testing';
import { entryOf, greyedIds, usableIds } from '../../testing/menus';
import { ApiMock, fakeConfig, item, limitedConfig, loadConfig, mockApi, testProviders } from '../../testing/fakes';
import { ClientConfig } from '../core/models/config.models';
import { DirectoryListing, LibraryItem } from '../core/models/models';
import { Rights } from '../core/rights';
import { ItemMenu } from '../files/commands/item-menu';
import { Dialogs } from '../library/dialogs.service';
import { FolderMenu } from '../library/folder-menu';
import { ListingStore } from '../library/listing.store';
import { SearchLinkMenu } from '../library/quick-links/search-link-menu';
import { SidebarService } from '../library/sidebar/sidebar.service';
import { askOf } from './share-commands';

const ON = { on: true, maxDays: 0, requirePassword: false, maxItems: 1000 };
const folder = item('Media/Holidays', { kind: 'directory' });
const photo = item('Media/beach.jpg', { size: 2048 });

let api: ApiMock;
let store: ListingStore;
let open: ReturnType<typeof vi.fn>;

function listing(access: DirectoryListing['access'] = null): DirectoryListing {
    return {
        path: 'Media',
        name: 'Media',
        parentPath: '',
        items: [folder, photo],
        offset: 0,
        limit: 100,
        total: 2,
        directoryCount: 1,
        fileCount: 1,
        access,
    };
}

async function setUp(config: ClientConfig = fakeConfig({ shares: ON }), registered = true): Promise<void> {
    api = mockApi();
    TestBed.configureTestingModule({ providers: testProviders(api) });
    await loadConfig(api, config);
    store = TestBed.inject(ListingStore);
    vi.spyOn(TestBed.inject(SidebarService), 'refresh').mockImplementation(() => {});
    api.siblings.mockResolvedValue({ path: 'Media', previous: null, next: null, position: 1, count: 1 });
    api.browse.mockResolvedValue(listing());
    store.route.set({ path: 'Media', q: '', sort: '', desc: false });
    await store.load();
    open = vi.fn();
    if (registered) TestBed.inject(Dialogs).share.set({ open } as never);
}

function menuOf(target: LibraryItem): string[] {
    return usableIds(TestBed.inject(ItemMenu).entries(target));
}

afterEach(() => {
    vi.restoreAllMocks();
    TestBed.resetTestingModule();
});

describe('Share…', () => {
    it('shares a file or a folder from its menu', async () => {
        await setUp();

        entryOf(TestBed.inject(ItemMenu).entries(folder), 'share').run();

        expect(open).toHaveBeenCalledWith({ kind: 'path', path: 'Media/Holidays', name: 'Holidays', folder: true });
        expect(menuOf(photo)).toContain('share');
    });

    it('shares the selection as items, in the order of the listing', async () => {
        await setUp();
        store.select(photo, true);
        store.select(folder, true);

        entryOf(TestBed.inject(ItemMenu).entries(photo), 'share').run();

        expect(open).toHaveBeenCalledWith(askOf([folder, photo]));
        expect(askOf([photo, folder])).toEqual({
            kind: 'items',
            items: [
                { path: 'Media/beach.jpg', name: 'beach.jpg', folder: false },
                { path: 'Media/Holidays', name: 'Holidays', folder: true },
            ],
        });
    });

    it("is hidden while the space's links are off, without the right, and until the dialog is loaded", async () => {
        await setUp(fakeConfig({ shares: { ...ON, on: false } }));
        expect(menuOf(photo)).not.toContain('share');
        TestBed.resetTestingModule();

        await setUp(limitedConfig([Rights.browse, Rights.viewFiles], { shares: null }));
        expect(menuOf(photo)).not.toContain('share');
        TestBed.resetTestingModule();

        await setUp(fakeConfig({ shares: ON }), false);
        expect(menuOf(photo)).not.toContain('share');
    });

    it('is hidden in a search everywhere', async () => {
        await setUp();
        store.route.set({ path: 'Media', q: 'beach', all: true, sort: '', desc: false });

        expect(menuOf(photo)).not.toContain('share');
    });

    it("is greyed out where a folder rule doesn't let the account share", async () => {
        await setUp();
        const rights = [Rights.browse, Rights.viewFiles, Rights.share];
        api.browse.mockResolvedValue(
            listing({ rights, pathOnly: false, children: { Holidays: { rights: [Rights.browse], pathOnly: false } } }),
        );
        await store.load();

        expect(greyedIds(TestBed.inject(ItemMenu).entries(folder))).toContain('share');
        expect(entryOf(TestBed.inject(ItemMenu).entries(folder), 'share').title).toBe('You may not share “Holidays”.');
        expect(menuOf(photo)).toContain('share');
    });

    it("shares the folder listed from the page's menu, never the library's top", async () => {
        await setUp();
        const menu = TestBed.inject(FolderMenu);

        entryOf(menu.entries(), 'share').run!();
        expect(open).toHaveBeenCalledWith({ kind: 'path', path: 'Media', name: 'Media', folder: true });

        store.route.set({ path: '', q: '', sort: '', desc: false });
        expect(usableIds(menu.entries())).not.toContain('share');
    });

    it("shares a search's results, from the search and from a saved search", async () => {
        await setUp();
        store.route.set({ path: 'Media', q: 'beach', sort: '', desc: false });

        // The search's wording, proposed as the name, is loaded when the entry runs.
        entryOf(TestBed.inject(FolderMenu).entries(), 'share').run!();
        await vi.waitFor(() =>
            expect(open).toHaveBeenLastCalledWith(
                expect.objectContaining({ kind: 'query', query: 'beach', folder: 'Media', name: expect.any(String) }),
            ),
        );

        const saved = { id: 3, path: 'Media', name: 'Sea', kind: 'directory', exists: true, query: 'sea', order: null };
        entryOf(TestBed.inject(SearchLinkMenu).entries(saved as never), 'share').run!();
        await vi.waitFor(() =>
            expect(open).toHaveBeenLastCalledWith({ kind: 'query', query: 'sea', folder: 'Media', name: 'Sea' }),
        );
    });
});

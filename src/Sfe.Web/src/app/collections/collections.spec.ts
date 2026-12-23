import { TestBed } from '@angular/core/testing';
import { convertToParamMap } from '@angular/router';
import { entryOf, usableIds } from '../../testing/menus';
import { ALL_RIGHTS, ApiMock, item, limitedConfig, loadConfig, mockApi, testProviders } from '../../testing/fakes';
import { LibraryItem } from '../core/models/models';
import { Rights } from '../core/rights';
import { ItemMenu } from '../files/commands/item-menu';
import { Dialogs } from '../library/dialogs.service';
import { collectionParams, readRoute, routeParams } from '../library/library-route';
import { SearchResults } from '../library/library.models';
import { ListingStore } from '../library/listing.store';
import { SidebarService } from '../library/sidebar/sidebar.service';
import { CollectionView } from './collection.models';
import { CollectionEditor } from './collection-editor';
import { moveBlock, moveDown, moveUp } from './collection-order';
import { CollectionState } from './collection-state';

const [a, b, c, d] = ['A/a.jpg', 'B/b.jpg', 'A/c.jpg', 'C/d.mp4'].map((path) => item(path));
const holidays: CollectionView = {
    id: 7,
    name: 'Holidays',
    mine: true,
    owner: 'admin',
    shared: false,
    cover: 'A/a.jpg',
    coverChosen: false,
    createdAt: '2026-12-07T10:00:00Z',
    updatedAt: '2026-12-07T10:00:00Z',
    count: 4,
};

let api: ApiMock;
let store: ListingStore;

function page(items: LibraryItem[], next: string | null = null): SearchResults {
    return { query: '', path: '', items, limit: 50, hasMore: next !== null, next, total: 4 };
}

async function listCollection(view: CollectionView = holidays, rights = ALL_RIGHTS): Promise<void> {
    api = mockApi();
    TestBed.configureTestingModule({ providers: testProviders(api) });
    await loadConfig(api, limitedConfig(rights));
    vi.spyOn(TestBed.inject(SidebarService), 'refresh').mockImplementation(() => {});
    store = TestBed.inject(ListingStore);
    api.collectionItems.mockResolvedValue(page([a, b, c, d]));
    store.route.set({ col: view.id, c: null, path: '', q: '', sort: '', desc: false });
    await store.load();
    const state = TestBed.inject(CollectionState);
    state.current.set(view);
    state.editor.set(TestBed.runInInjectionContext(() => new CollectionEditor()));
}

function paths(items: readonly LibraryItem[]): string[] {
    return items.map((each) => each.path);
}

afterEach(() => {
    vi.restoreAllMocks();
    TestBed.resetTestingModule();
});

describe('collection order', () => {
    it('moves a block before another file, keeping its own order', () => {
        expect(paths(moveBlock([a, b, c, d], [d.path, b.path], a.path))).toEqual([b.path, d.path, a.path, c.path]);
        expect(paths(moveBlock([a, b, c, d], [a.path], null))).toEqual([b.path, c.path, d.path, a.path]);
    });

    it('moves up before the file before, and down after the file after', () => {
        expect(moveUp([a, b, c, d], [c.path])).toEqual({ paths: [c.path], before: b.path });
        expect(moveUp([a, b, c, d], [a.path])).toBeNull();
        expect(moveDown([a, b, c, d], [a.path, b.path])).toEqual({ paths: [a.path, b.path], before: d.path });
        expect(moveDown([a, b, c, d], [c.path])).toEqual({ paths: [c.path], before: null });
        expect(moveDown([a, b, c, d], [c.path], true)).toBeNull();
        expect(moveDown([a, b, c, d], [d.path])).toBeNull();
    });
});

describe('collection route', () => {
    it('reads and writes ?col= alone', () => {
        const route = readRoute(convertToParamMap({ col: '7', path: 'A', q: 'x' }));

        expect(route).toEqual({ col: 7, c: null, path: '', q: '', sort: '', desc: false });
        expect(routeParams(route)).toEqual({ col: 7, path: null, q: null, sort: null, desc: null });
        expect(collectionParams(7)).toEqual(routeParams(route));
        expect(readRoute(convertToParamMap({ col: 'x' })).col).toBeUndefined();
    });

    it('lists a collection page by page, as results from many folders', async () => {
        await listCollection();

        expect(api.collectionItems).toHaveBeenCalledWith(7, { after: null, limit: 50 }, expect.anything());
        expect(paths(store.items())).toEqual([a.path, b.path, c.path, d.path]);
        expect(store.searching()).toBe(true);
        expect(store.timeline()).toBe(false);
    });
});

describe('collection commands', () => {
    it('offers Add to collection on files, once the dialog is there', async () => {
        await listCollection();
        const add = vi.fn();
        const menu = TestBed.inject(ItemMenu);

        expect(usableIds(menu.entries(a))).not.toContain('collection');
        TestBed.inject(Dialogs).collection.set({ add } as never);
        entryOf(menu.entries(a), 'collection').run();

        expect(add).toHaveBeenCalledWith([a.path]);
        expect(usableIds(menu.entries(item('A', { kind: 'directory' })))).not.toContain('collection');
    });

    it('gives no collection entries without the right', async () => {
        await listCollection(
            holidays,
            ALL_RIGHTS.filter((right) => right !== Rights.editCollections),
        );
        TestBed.inject(Dialogs).collection.set({ add: vi.fn() } as never);

        const ids = usableIds(TestBed.inject(ItemMenu).entries(b));

        expect(ids).not.toContain('collection');
        expect(ids).not.toContain('collectionRemove');
    });

    it('moves a file down at once, then on the server', async () => {
        await listCollection();
        api.moveInCollection.mockResolvedValue(undefined);

        entryOf(TestBed.inject(ItemMenu).entries(a), 'collectionDown').run();

        expect(paths(store.items())).toEqual([b.path, a.path, c.path, d.path]);
        expect(api.moveInCollection).toHaveBeenCalledWith(7, [a.path], c.path);
    });

    it('takes files out and makes one the cover', async () => {
        await listCollection();
        api.removeFromCollection.mockResolvedValue({ ...holidays, count: 3 });
        api.setCollectionCover.mockResolvedValue({ ...holidays, cover: c.path, coverChosen: true });
        const menu = TestBed.inject(ItemMenu);

        entryOf(menu.entries(b), 'collectionRemove').run();
        entryOf(menu.entries(c), 'collectionCover').run();
        await vi.waitFor(() => expect(store.items().length).toBe(3));

        expect(api.removeFromCollection).toHaveBeenCalledWith(7, [b.path]);
        await vi.waitFor(() => expect(TestBed.inject(CollectionState).current()?.cover).toBe(c.path));
        expect(usableIds(menu.entries(c))).not.toContain('collectionCover');
    });

    it("offers nothing to change in someone else's shared collection", async () => {
        await listCollection({ ...holidays, mine: false, shared: true, owner: 'ana' });

        const ids = usableIds(TestBed.inject(ItemMenu).entries(a));

        expect(ids.filter((id) => id.startsWith('collection') && id !== 'collection')).toEqual([]);
    });
});

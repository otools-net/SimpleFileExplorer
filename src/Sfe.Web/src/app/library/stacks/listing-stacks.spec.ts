import { TestBed } from '@angular/core/testing';
import { DirectoryListing, LibraryItem } from '../../core/models/models';
import { entryOf } from '../../../testing/menus';
import { ApiMock, fakeConfig, item, loadConfig, mockApi, testProviders } from '../../../testing/fakes';
import { ItemMenu } from '../../files/commands/item-menu';
import { Dialogs } from '../dialogs.service';
import { ListingStore } from '../listing.store';
import { SidebarService } from '../sidebar/sidebar.service';

const raw = item('Trip/IMG_1.CR2', { kind: 'image' });
const jpeg = item('Trip/IMG_1.JPG', { kind: 'image' });
const live = item('Trip/IMG_2.HEIC', { kind: 'image' });
const motion = item('Trip/IMG_2.MOV', { kind: 'video', duration: 3 });
const alone = item('Trip/IMG_3.JPG', { kind: 'image' });

function page(items: LibraryItem[], offset: number, total: number): DirectoryListing {
    return {
        path: 'Trip',
        name: 'Trip',
        parentPath: '',
        items,
        offset,
        limit: items.length,
        total,
        directoryCount: 0,
        fileCount: total,
    };
}

const paths = (items: LibraryItem[]) => items.map((file) => file.path);

describe('ListingStore stacks', () => {
    let api: ApiMock;
    let store: ListingStore;

    beforeEach(async () => {
        localStorage.clear();
        api = mockApi();
        TestBed.configureTestingModule({ providers: testProviders(api) });
        await loadConfig(api, fakeConfig({ pageSize: 2 }));
        store = TestBed.inject(ListingStore);
        vi.spyOn(TestBed.inject(SidebarService), 'refresh').mockImplementation(() => {});
        api.siblings.mockResolvedValue({ path: 'Trip', previous: null, next: null, position: 0, count: 0 });
        store.route.set({ path: 'Trip', q: '', sort: '', desc: false });
    });

    afterEach(() => vi.restoreAllMocks());

    async function loadAll(): Promise<void> {
        api.browse
            .mockResolvedValueOnce(page([raw, jpeg], 0, 5))
            .mockResolvedValueOnce(page([live, motion], 2, 5))
            .mockResolvedValueOnce(page([alone], 4, 5));
        await store.load();
        await store.loadMore();
        await store.loadMore();
    }

    it('shows each stack once, by its cover, and the viewer steps over it once', async () => {
        await loadAll();
        expect(paths(store.stacks.files())).toEqual([jpeg.path, live.path, alone.path]);
        expect(paths(store.viewable())).toEqual([jpeg.path, live.path, alone.path]);
        expect(store.items()).toHaveLength(5);
    });

    it('shows a pair split by a page as one file until its other file comes, then as one tile', async () => {
        api.browse.mockResolvedValueOnce(page([alone, raw], 0, 3)).mockResolvedValueOnce(page([jpeg], 2, 3));
        await store.load();
        expect(paths(store.stacks.files())).toEqual([alone.path, raw.path]);

        await store.loadMore();
        // The tile stays where the RAW file was, now showing the JPEG.
        expect(paths(store.stacks.files())).toEqual([alone.path, jpeg.path]);
    });

    it('selects and deselects every file of a stack, the selection holding them all', async () => {
        await loadAll();
        store.select(jpeg, true);
        expect(paths(store.selectedItems())).toEqual([jpeg.path, raw.path]);
        expect(store.selection().size).toBe(2);

        store.select(alone, true, true);
        expect(paths(store.selectedItems())).toEqual([jpeg.path, raw.path, live.path, motion.path, alone.path]);

        store.select(live, false);
        expect(paths(store.selectedItems())).toEqual([jpeg.path, raw.path, alone.path]);
    });

    it('shows every file on its own once turned off, in this browser', async () => {
        await loadAll();
        store.stacks.turn(false);
        expect(store.stacks.files()).toHaveLength(5);
        expect(store.stacks.found().size).toBe(4);
        expect(localStorage.getItem('sfe.stacks')).toBe('off');

        store.select(jpeg, true);
        expect(paths(store.selectedItems())).toEqual([jpeg.path]);
    });

    it("acts on every file of a stack from its tile's menu, and says so", async () => {
        await loadAll();
        const dialogs = TestBed.inject(Dialogs);
        const remove = vi.fn();
        dialogs.delete.set({ open: remove } as never);
        dialogs.viewer.set({ open: vi.fn() } as never);
        const menu = TestBed.inject(ItemMenu);

        const entries = menu.entries(jpeg);
        expect(entryOf(entries, 'delete').title).toContain('2 files of this stack');
        expect(entryOf(entries, 'open')).toBeTruthy();
        expect(menu.target(jpeg).name).toContain('a stack of 2 files');

        entryOf(entries, 'delete').run();
        expect(paths(remove.mock.calls[0][0] as LibraryItem[])).toEqual([jpeg.path, raw.path]);
    });
});

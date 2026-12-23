import { ComponentFixture, TestBed } from '@angular/core/testing';
import { DirectoryListing, FolderOrder } from '../../core/models/models';
import { Rights } from '../../core/rights';
import {
    ALL_RIGHTS,
    ApiMock,
    item,
    limitedConfig,
    loadConfig,
    mockApi,
    settle,
    testProviders,
} from '../../../testing/fakes';
import { ListingStore } from '../listing.store';
import { LocationComponent } from '../location/location.component';
import { SortMenu } from '../location/sort-menu';
import { SidebarService } from '../sidebar/sidebar.service';

describe('Folder order', () => {
    let api: ApiMock;
    let store: ListingStore;
    let fixture: ComponentFixture<LocationComponent>;
    let element: HTMLElement;

    /** An entry of the sort button's menu (`SortMenu`), read again at each call as the menu does when it opens. */
    const entry = (id: string) =>
        TestBed.inject(SortMenu)
            .entries()
            .find((e) => e.id === id) ?? null;
    const keep = () => entry('keepOrder');
    const sortButton = () => element.querySelector<HTMLButtonElement>('.sort-button')!;

    function listing(order: FolderOrder | null): DirectoryListing {
        const items = [item('Media/a.jpg'), item('Media/b.jpg')];
        return {
            path: 'Media',
            name: 'Media',
            parentPath: '',
            items,
            offset: 0,
            limit: 100,
            total: 2,
            directoryCount: 0,
            fileCount: 2,
            folderOrder: order,
        };
    }

    async function show(order: FolderOrder | null, rights = ALL_RIGHTS, q = ''): Promise<void> {
        api = mockApi();
        TestBed.configureTestingModule({ providers: testProviders(api) });
        await loadConfig(api, limitedConfig(rights));
        store = TestBed.inject(ListingStore);
        vi.spyOn(store, 'navigate').mockImplementation(() => {});
        vi.spyOn(TestBed.inject(SidebarService), 'refresh').mockImplementation(() => {});
        api.siblings.mockResolvedValue({ path: 'Media', previous: null, next: null, position: 0, count: 0 });
        api.browse.mockResolvedValue(listing(order));
        api.search.mockResolvedValue({ query: q, path: 'Media', items: [], limit: 50, hasMore: false, next: null });
        api.setFolderOrder.mockResolvedValue({ path: 'Media', order: null });
        api.clearFolderOrder.mockResolvedValue({ path: 'Media', order: null });
        store.route.set({ path: 'Media', q, sort: 'name', desc: false });
        await store.load();
        fixture = TestBed.createComponent(LocationComponent);
        element = fixture.nativeElement;
        await settle();
    }

    afterEach(() => {
        TestBed.resetTestingModule();
        vi.restoreAllMocks();
    });

    it("asks for the folder's own order, and lists it in that order, shown in the sort", async () => {
        await show({ field: 'modified', descending: true });

        expect(api.browse).toHaveBeenCalledWith(expect.objectContaining({ folderOrder: true }), expect.anything());
        expect(store.sort()).toBe('modified');
        expect(store.descending()).toBe(true);
        expect(entry('sort-modified')!.checked).toBe(true);
        expect(entry('descending')!.checked).toBe(true);
        expect(sortButton().querySelector('.sort-direction')!.classList).toContain('desc');
        expect(sortButton().querySelector('.sort-kept')).not.toBeNull();
        expect(sortButton().title).toBe('Sorted by Date modified, descending. This folder keeps this order.');
        expect(keep()!.checked).toBe(true);
        expect(keep()!.title).toBe(
            'This folder keeps its own order. Choose this again to list the folder in the order of the other folders.',
        );
    });

    it('keeps the order shown for the folder, and loads it again', async () => {
        await show(null);
        expect(keep()!.checked).toBe(false);
        expect(sortButton().querySelector('.sort-kept')).toBeNull();
        api.browse.mockClear();

        keep()!.run!();
        await settle();

        expect(api.setFolderOrder).toHaveBeenCalledWith('Media', 'name', false);
        expect(api.browse).toHaveBeenCalled();
    });

    it("changes the folder's own order from the sort while it keeps one, not the address", async () => {
        await show({ field: 'size', descending: false });

        entry('sort-type')!.run!();
        await settle();
        entry('descending')!.run!();
        await settle();

        expect(api.setFolderOrder.mock.calls).toEqual([
            ['Media', 'type', false],
            ['Media', 'size', true],
        ]);
        expect(store.navigate).not.toHaveBeenCalled();
    });

    it('forgets it with the same entry', async () => {
        await show({ field: 'size', descending: false });

        keep()!.run!();
        await settle();

        expect(api.clearFolderOrder).toHaveBeenCalledWith('Media');
    });

    it('is not offered without the right, nor in a search', async () => {
        await show(
            null,
            ALL_RIGHTS.filter((right) => right !== Rights.folderOrder),
        );
        expect(keep()).toBeNull();
        expect(api.browse).toHaveBeenCalledWith(expect.objectContaining({ folderOrder: false }), expect.anything());

        TestBed.resetTestingModule();
        await show(null, ALL_RIGHTS, 'beach');
        expect(keep()).toBeNull();
    });
});

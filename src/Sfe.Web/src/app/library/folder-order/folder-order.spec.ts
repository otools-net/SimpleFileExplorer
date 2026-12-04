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
import { SidebarService } from '../sidebar/sidebar.service';

describe('Folder order', () => {
    let api: ApiMock;
    let store: ListingStore;
    let fixture: ComponentFixture<LocationComponent>;
    let element: HTMLElement;

    const keep = () => element.querySelector<HTMLButtonElement>('.sort-keep');
    const select = () => element.querySelector<HTMLSelectElement>('#sort-select')!;
    const direction = () => element.querySelector<HTMLButtonElement>('.sort-direction')!;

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
        expect(select().value).toBe('modified');
        expect(direction().classList).toContain('desc');
        expect(keep()!.getAttribute('aria-pressed')).toBe('true');
        expect(keep()!.title).toBe(
            'This folder keeps its own order. Click to list it in the order of the other folders again.',
        );
    });

    it('keeps the order shown for the folder, and loads it again', async () => {
        await show(null);
        expect(keep()!.getAttribute('aria-pressed')).toBe('false');
        api.browse.mockClear();

        keep()!.click();
        await settle();

        expect(api.setFolderOrder).toHaveBeenCalledWith('Media', 'name', false);
        expect(api.browse).toHaveBeenCalled();
    });

    it("changes the folder's own order from the sort while it keeps one, not the address", async () => {
        await show({ field: 'size', descending: false });

        select().value = 'type';
        select().dispatchEvent(new Event('change'));
        await settle();
        direction().click();
        await settle();

        expect(api.setFolderOrder.mock.calls).toEqual([
            ['Media', 'type', false],
            ['Media', 'size', true],
        ]);
        expect(store.navigate).not.toHaveBeenCalled();
    });

    it('forgets it with the same button', async () => {
        await show({ field: 'size', descending: false });

        keep()!.click();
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

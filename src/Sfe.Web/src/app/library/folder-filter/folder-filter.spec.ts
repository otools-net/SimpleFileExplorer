import { TestBed } from '@angular/core/testing';
import { DirectoryListing, LibraryItem } from '../../core/models/models';
import { ApiMock, fakeConfig, item, loadConfig, mockApi, testProviders } from '../../../testing/fakes';
import { ListingStore } from '../listing.store';
import { SidebarService } from '../sidebar/sidebar.service';
import { FolderFilter } from './folder-filter';
import { FILTER_PAUSE_MS, FolderFilterBoxComponent } from './folder-filter-box.component';

function listing(items: LibraryItem[], total = items.length): DirectoryListing {
    return {
        path: 'Photos',
        name: 'Photos',
        parentPath: '',
        items,
        offset: 0,
        limit: 100,
        total,
        directoryCount: 0,
        fileCount: total,
    };
}

describe('FolderFilter', () => {
    let api: ApiMock;
    let store: ListingStore;
    let filter: FolderFilter;

    const a = item('Photos/beach.jpg');
    const b = item('Photos/Beach 2.jpg');
    const c = item('Photos/city.jpg');

    beforeEach(async () => {
        api = mockApi();
        TestBed.configureTestingModule({ providers: testProviders(api) });
        await loadConfig(api, fakeConfig({ pageSize: 100 }));
        store = TestBed.inject(ListingStore);
        filter = TestBed.inject(FolderFilter);
        vi.spyOn(TestBed.inject(SidebarService), 'refresh').mockImplementation(() => {});
        api.siblings.mockResolvedValue({ path: 'Photos', previous: null, next: null, position: 0, count: 0 });
        api.browse.mockResolvedValue(listing([a, b, c]));
        store.route.set({ path: 'Photos', q: '', sort: '', desc: false });
        await store.load();
    });

    afterEach(() => {
        vi.useRealTimers();
        vi.restoreAllMocks();
    });

    it('asks the folder with the text applied, and only for that folder', async () => {
        filter.show(store.route(), 3);
        filter.applied.set('beach');
        api.browse.mockResolvedValue(listing([a, b]));
        await store.load();

        expect(api.browse).toHaveBeenLastCalledWith(
            expect.objectContaining({ nameFilter: 'beach' }),
            expect.anything(),
        );
        expect(store.items()).toEqual([a, b]);

        store.route.set({ path: 'Other', q: '', sort: '', desc: false });
        await store.load();
        expect(api.browse.mock.lastCall?.[0].nameFilter).toBeUndefined();
        expect(filter.open()).toBe(false);
    });

    it('ends with a search, the timeline and a collection, but stays when the folder is sorted otherwise', () => {
        const route = store.route();
        filter.show(route, 3);
        filter.applied.set('x');

        expect(filter.textFor({ ...route, sort: 'size', desc: true }, false)).toBe('x');
        expect(filter.textFor(route, true)).toBe('');
        expect(filter.open()).toBe(false);

        filter.show(route, 3);
        filter.applied.set('x');
        expect(filter.textFor({ ...route, q: 'beach' }, false)).toBe('');
        filter.show(route, 3);
        expect(filter.textFor({ ...route, col: 4 }, false)).toBe('');
        expect(FolderFilter.filterable({ ...route, c: 2 }, false)).toBe(true);
    });

    it('the box lists as typing pauses, tells N of M items, and Esc shows the whole folder again', async () => {
        vi.useFakeTimers();
        filter.show(store.route(), 3);
        const fixture = TestBed.createComponent(FolderFilterBoxComponent);
        fixture.detectChanges();
        const input = fixture.nativeElement.querySelector('input') as HTMLInputElement;
        const settle = async () => {
            await vi.advanceTimersByTimeAsync(1);
            fixture.detectChanges();
        };
        api.browse.mockClear();
        api.browse.mockResolvedValue(listing([a, b]));

        input.value = 'bea';
        input.dispatchEvent(new Event('input'));
        input.value = 'beach';
        input.dispatchEvent(new Event('input'));
        expect(api.browse).not.toHaveBeenCalled();
        await vi.advanceTimersByTimeAsync(FILTER_PAUSE_MS);
        await settle();

        expect(api.browse).toHaveBeenCalledTimes(1);
        expect(api.browse.mock.calls[0][0]).toMatchObject({ nameFilter: 'beach' });
        expect(fixture.nativeElement.querySelector('.folder-filter-count').textContent).toContain('2 of 3 items');

        api.browse.mockResolvedValue(listing([a, b, c]));
        input.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
        await settle();
        expect(filter.open()).toBe(false);
        expect(api.browse.mock.lastCall?.[0].nameFilter).toBeUndefined();
        expect(store.items()).toEqual([a, b, c]);
    });
});

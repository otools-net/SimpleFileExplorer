import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { LibraryItem } from '../core/models/models';
import { ApiMock, fakeConfig, item, loadConfig, mockApi, testProviders } from '../../testing/fakes';
import { SearchResults } from './library.models';
import { ListingStore } from './listing.store';
import { SidebarService } from './sidebar/sidebar.service';
import { ViewerSteps } from './viewer/viewer-steps';

function results(items: LibraryItem[], next: string | null = null): SearchResults {
    return { query: '', path: 'Photos', items, limit: 2, hasMore: next !== null, next };
}

describe('ListingStore in the timeline view', () => {
    let api: ApiMock;
    let store: ListingStore;

    const july = item('Photos/july.jpg', { takenAt: '2024-07-14T10:30:15' });
    const june = item('Photos/june.jpg', { takenAt: '2024-06-02T08:00:00' });
    const may = item('Photos/may.mp4', { kind: 'video', takenAt: '2024-05-01T12:00:00' });

    beforeEach(async () => {
        localStorage.clear();
        api = mockApi();
        TestBed.configureTestingModule({ providers: testProviders(api) });
        await loadConfig(api, fakeConfig({ pageSize: 3, searchPageSize: 2 }));
        store = TestBed.inject(ListingStore);
        vi.spyOn(TestBed.inject(SidebarService), 'refresh').mockImplementation(() => {});
        api.siblings.mockResolvedValue({ path: '', previous: null, next: null, position: 0, count: 0 });
        store.route.set({ path: 'Photos', q: '', sort: 'name', desc: false });
    });

    afterEach(() => vi.restoreAllMocks());

    it('lists the pictures and videos below the folder by date taken, newest first, until the grid', async () => {
        api.search.mockResolvedValue(results([july, june], 'next'));
        api.browse.mockResolvedValue({ ...results([]), items: [], offset: 0, total: 0 } as never);

        store.setView('timeline');
        await vi.waitFor(() => expect(store.items()).toEqual([july, june]));

        expect(store.timeline()).toBe(true);
        expect(store.sort()).toBe('taken');
        expect(store.descending()).toBe(true);
        expect(api.search).toHaveBeenCalledWith(
            { q: '', path: 'Photos', after: null, limit: 2, sort: 'taken', desc: true, picturesAndVideos: true },
            expect.anything(),
        );
        store.setView('grid');
        expect(store.timeline()).toBe(false);
        await vi.waitFor(() => expect(api.browse).toHaveBeenCalled());
    });

    it('starts again at a month, reads back before it, and leaves folder changes to the timeline', async () => {
        store.setView('timeline');
        api.search.mockResolvedValue(results([june, may]));
        await store.load();

        api.search.mockResolvedValueOnce(results([may]));
        expect(await store.timelineRun.loadFrom('cursor-of-may')).toBe(true);
        store.timelineRun.prepend([july, june, may]);
        await store.refresh();
        store.applyAdded(item('Photos/new folder', { kind: 'directory' }));

        expect(api.search).toHaveBeenLastCalledWith(
            expect.objectContaining({ after: 'cursor-of-may' }),
            expect.anything(),
        );
        expect(store.items()).toEqual([july, june, may]);
        expect(api.browse).not.toHaveBeenCalled();
    });

    it('keeps the place to go back to for the timeline instead of loading as many items again', async () => {
        store.setView('timeline');
        api.search.mockResolvedValue(results([july], 'next'));
        await store.load();
        api.search.mockClear();

        await store.load({ scrollY: 5000, loaded: 400 });

        expect(api.search).toHaveBeenCalledTimes(1);
        expect(store.timelineRun.restore()).toEqual({ scrollY: 5000, loaded: 400 });
    });

    it('lets the viewer step back past the first item loaded', async () => {
        store.setView('timeline');
        api.search.mockResolvedValue(results([june]));
        await store.load();
        const shown = signal<LibraryItem | null>(june);
        const steps = TestBed.runInInjectionContext(() => new ViewerSteps(store, shown));
        store.timelineRun.earlier.set(async () => {
            store.timelineRun.prepend([july]);
            return true;
        });

        expect(steps.neighbours().earlier).toBe(true);
        expect(await steps.target(-1)).toEqual(july);
    });
});

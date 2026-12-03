import { TestBed } from '@angular/core/testing';
import { ApiError } from '../../core/api/api.service';
import { DirectoryListing, LibraryItem } from '../../core/models/models';
import { TrickplayMarksService } from '../../trickplay/trickplay-marks.service';
import { ApiMock, fakeConfig, item, loadConfig, mockApi, settle, testProviders } from '../../../testing/fakes';
import { ListingStore } from '../listing.store';
import { SidebarService } from '../sidebar/sidebar.service';

let api: ApiMock;
let store: ListingStore;

function listing(items: LibraryItem[], hasMore = false): DirectoryListing {
    return {
        path: '',
        name: 'Root',
        parentPath: null,
        items,
        offset: 0,
        limit: 100,
        total: items.length + (hasMore ? 1 : 0),
        directoryCount: 0,
        fileCount: items.length,
    };
}

async function setUp(config = fakeConfig()): Promise<void> {
    localStorage.clear();
    api = mockApi();
    TestBed.configureTestingModule({ providers: testProviders(api) });
    await loadConfig(api, config);
    store = TestBed.inject(ListingStore);
    vi.spyOn(TestBed.inject(SidebarService), 'refresh').mockImplementation(() => {});
    api.siblings.mockResolvedValue({ path: '', previous: null, next: null, position: 0, count: 0 });
}

async function list(items: LibraryItem[], hasMore = false): Promise<void> {
    api.browse.mockResolvedValue(listing(items, hasMore));
    await store.load();
}

afterEach(() => vi.restoreAllMocks());

describe('TrickplayMarksService', () => {
    const video = item('v.mp4');
    const other = item('w.mkv');

    it('asks nothing while trickplay is off', async () => {
        await setUp();
        await list([video]);
        TestBed.inject(TrickplayMarksService);
        TestBed.tick();
        await settle();

        expect(api.trickplayStates).not.toHaveBeenCalled();
        expect(await TestBed.inject(TrickplayMarksService).load('v.mp4', () => true)).toBeNull();
    });

    it('asks for the states of the listed videos only, and shows them', async () => {
        await setUp(fakeConfig({ features: { thumbnails: true, trickplay: true } }));
        api.trickplayStates.mockResolvedValue({ running: true, files: { 'v.mp4': 'running' } });
        await list([item('a.jpg'), video, other]);
        const marks = TestBed.inject(TrickplayMarksService);
        TestBed.tick();
        await settle();

        expect(api.trickplayStates).toHaveBeenCalledWith(['v.mp4', 'w.mkv']);
        expect([...marks.states()]).toEqual([['v.mp4', 'running']]);
    });

    it('keeps the marks through a failed request', async () => {
        await setUp(fakeConfig({ features: { thumbnails: true, trickplay: true } }));
        api.trickplayStates
            .mockResolvedValueOnce({ running: true, files: { 'v.mp4': 'pending' } })
            .mockRejectedValue(new ApiError(0, 'offline'));
        await list([video]);
        const marks = TestBed.inject(TrickplayMarksService);
        TestBed.tick();
        await settle();

        await list([video, other]);
        TestBed.tick();
        await settle();

        expect(api.trickplayStates).toHaveBeenCalledTimes(2);
        expect([...marks.states()]).toEqual([['v.mp4', 'pending']]);
    });
});

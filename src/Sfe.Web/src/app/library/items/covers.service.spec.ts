import { TestBed } from '@angular/core/testing';
import { ApiError } from '../../core/api/api.service';
import { DirectoryListing, LibraryItem } from '../../core/models/models';
import { FolderCover } from '../library.models';
import {
    ApiMock,
    deferred,
    fakeConfig,
    intersect,
    item,
    loadConfig,
    mockApi,
    settle,
    testProviders,
} from '../../../testing/fakes';
import { ListingStore } from '../listing.store';
import { SidebarService } from '../sidebar/sidebar.service';
import { CoversService } from './covers.service';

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

describe('CoversService', () => {
    let covers: CoversService;
    const card = () => document.createElement('div');

    beforeEach(async () => {
        await setUp();
        await list([]);
        covers = TestBed.inject(CoversService);
        TestBed.tick();
    });

    it('asks once for the folders that came into view together, and keeps their covers', async () => {
        const [a, b, c] = [card(), card(), card()];
        api.folderCovers.mockResolvedValue([{ path: 'A', items: [item('A/1.jpg')] }] as FolderCover[]);
        covers.watch(a, 'A');
        covers.watch(b, 'B');
        covers.watch(c, 'C');

        intersect(a, b);
        await settle();

        expect(api.folderCovers).toHaveBeenCalledTimes(1);
        expect(api.folderCovers.mock.lastCall![0]).toEqual(['A', 'B']);
        expect(covers.covers().get('A')).toEqual([item('A/1.jpg')]);
        // A folder without pictures is known too: it isn't asked for again.
        expect(covers.covers().get('B')).toEqual([]);
        expect(covers.covers().has('C')).toBe(false);
    });

    it('does not ask again for a known folder, nor for an unwatched card', async () => {
        api.folderCovers.mockResolvedValue([]);
        const a = card();
        covers.watch(a, 'A');
        intersect(a);
        await settle();

        const again = card();
        covers.watch(again, 'A');
        const gone = card();
        covers.watch(gone, 'B');
        covers.unwatch(gone);
        intersect(again, gone);
        await settle();

        expect(api.folderCovers).toHaveBeenCalledTimes(1);
    });

    it('asks in parts of 100 folders', async () => {
        api.folderCovers.mockResolvedValue([]);
        const cards = Array.from({ length: 150 }, (_, i) => {
            const element = card();
            covers.watch(element, `F${i}`);
            return element;
        });

        intersect(...cards);
        await settle();
        await settle();

        expect(api.folderCovers.mock.calls.map(([paths]) => paths.length)).toEqual([100, 50]);
    });

    it('forgets the covers, and drops late answers, when the listing changes', async () => {
        const late = deferred<FolderCover[]>();
        api.folderCovers.mockReturnValue(late.promise);
        const a = card();
        covers.watch(a, 'A');
        intersect(a);
        await settle();

        await list([]);
        TestBed.tick();
        late.resolve([{ path: 'A', items: [item('A/1.jpg')] }]);
        await settle();

        expect(covers.covers().size).toBe(0);
    });

    it('leaves the folder icons when the covers cannot be loaded', async () => {
        api.folderCovers.mockRejectedValue(new ApiError(500, 'Boom'));
        const a = card();
        covers.watch(a, 'A');
        intersect(a);
        await settle();

        expect(covers.covers().size).toBe(0);
    });
});

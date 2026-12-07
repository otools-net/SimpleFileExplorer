import { TestBed } from '@angular/core/testing';
import { OwnWrites } from '../core/own-writes';
import { DirectoryListing, LibraryItem } from '../core/models/models';
import { ApiMock, deferred, fakeConfig, item, loadConfig, mockApi, settle, testProviders } from '../../testing/fakes';
import { ListingStore } from './listing.store';

function listing(items: LibraryItem[]): DirectoryListing {
    const count = items.length;
    return {
        path: '',
        name: 'Root',
        parentPath: null,
        items,
        offset: 0,
        limit: count,
        total: count,
        directoryCount: 0,
        fileCount: count,
    };
}

// ListingStore.refresh (the change feed) and this tab's renames and deletions (OwnWrites, ListingPages.reread).
describe('ListingStore.refresh and the writes of this tab', () => {
    let api: ApiMock;
    let store: ListingStore;
    let writes: OwnWrites;
    const a = item('a.jpg');
    const b = item('b.mp4');
    const c = item('c.txt');

    beforeEach(async () => {
        api = mockApi();
        TestBed.configureTestingModule({ providers: testProviders(api) });
        await loadConfig(api, fakeConfig({ pageSize: 3 }));
        store = TestBed.inject(ListingStore);
        writes = TestBed.inject(OwnWrites);
        api.siblings.mockResolvedValue({ path: '', previous: null, next: null, position: 0, count: 0 });
        api.browse.mockResolvedValue(listing([a, b]));
        await store.load();
    });

    afterEach(() => TestBed.resetTestingModule());

    it('waits for the answer of a rename: read before it, the file renamed would leave the listing', async () => {
        const rename = deferred<void>();
        const writing = writes.during(() => rename.promise);

        await store.refresh();
        await store.refresh();
        expect(api.browse).toHaveBeenCalledTimes(1);

        api.browse.mockResolvedValue(listing([b, c]));
        rename.resolve();
        await writing;
        await settle();
        expect(api.browse).toHaveBeenCalledTimes(2);
        expect(store.items()).toEqual([b, c]);
    });

    it('reads the folder again when a rename started while the folder was being read', async () => {
        const read = deferred<DirectoryListing>();
        api.browse.mockReturnValueOnce(read.promise).mockResolvedValue(listing([b, c]));

        const refreshing = store.refresh();
        await writes.during(async () => undefined);
        read.resolve(listing([b]));
        await refreshing;
        await settle();

        expect(api.browse).toHaveBeenCalledTimes(3);
        expect(store.items()).toEqual([b, c]);
    });

    it('applies a read that no write of this tab came across', async () => {
        await writes.during(async () => undefined);
        api.browse.mockResolvedValue(listing([b, c]));

        await store.refresh();

        expect(api.browse).toHaveBeenCalledTimes(2);
        expect(store.items()).toEqual([b, c]);
    });
});

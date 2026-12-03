import { TestBed } from '@angular/core/testing';
import { DirectoryListing, LibraryItem } from '../../core/models/models';
import { ApiMock, fakeConfig, item, loadConfig, mockApi, summary, tag, testProviders } from '../../../testing/fakes';
import { Dialogs } from '../dialogs.service';
import { ListingStore } from '../listing.store';
import { SidebarService } from '../sidebar/sidebar.service';
import { ViewerComponent } from '../viewer/viewer.component';
import { ItemActions } from './item-actions.service';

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

describe('ItemActions', () => {
    const photo = item('photo.jpg', { tags: [summary(tag('Sun'))] });
    const doc = item('report.zip');
    let viewer: { open: ReturnType<typeof vi.fn> };
    const click = (init: MouseEventInit = {}) => new MouseEvent('click', { button: 0, cancelable: true, ...init });

    beforeEach(async () => {
        await setUp();
        viewer = { open: vi.fn() };
        TestBed.inject(Dialogs).viewer.set(viewer as unknown as ViewerComponent);
        api.fileViewed.mockResolvedValue(undefined);
        await list([photo, doc]);
    });

    it('opens media in the viewer on a plain click', () => {
        const event = click();

        TestBed.inject(ItemActions).openFile(event, photo);

        expect(event.defaultPrevented).toBe(true);
        expect(viewer.open).toHaveBeenCalledWith(photo);
        expect(api.fileViewed).not.toHaveBeenCalled();
    });

    it('opens text files in the viewer too', () => {
        const event = click();
        const notes = item('notes.txt');

        TestBed.inject(ItemActions).openFile(event, notes);

        expect(event.defaultPrevented).toBe(true);
        expect(viewer.open).toHaveBeenCalledWith(notes);
    });

    it('lets the browser open other files, and modified clicks, recording the view', () => {
        const actions = TestBed.inject(ItemActions);
        const plain = click();
        const newTab = click({ ctrlKey: true });

        actions.openFile(plain, doc);
        actions.openFile(newTab, photo);

        expect(plain.defaultPrevented).toBe(false);
        expect(newTab.defaultPrevented).toBe(false);
        expect(viewer.open).not.toHaveBeenCalled();
        expect(api.fileViewed).toHaveBeenCalledWith(photo.path);
    });

    it('selects instead of opening while files are selected', () => {
        const actions = TestBed.inject(ItemActions);
        store.select(doc, true);

        const event = click();
        actions.openFile(event, photo);
        expect(event.defaultPrevented).toBe(true);
        expect(store.isSelected(photo.path)).toBe(true);

        actions.openFile(click(), photo);
        expect(store.isSelected(photo.path)).toBe(false);
        expect(viewer.open).not.toHaveBeenCalled();
    });

    it('still opens in a new tab while files are selected', () => {
        store.select(doc, true);
        const event = click({ metaKey: true });

        TestBed.inject(ItemActions).openFile(event, photo);

        expect(event.defaultPrevented).toBe(false);
        expect(store.isSelected(photo.path)).toBe(false);
    });

    it('searches for a tag clicked on a file', () => {
        const navigate = vi.spyOn(store, 'navigate').mockImplementation(() => {});

        TestBed.inject(ItemActions).searchTag(summary(tag('Big "Sky"')));

        expect(navigate).toHaveBeenCalledWith({ q: 't:"Big Sky"' });
    });
});

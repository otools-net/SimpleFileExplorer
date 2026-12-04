import { TestBed } from '@angular/core/testing';
import { DirectoryListing, LibraryItem } from '../../core/models/models';
import { Rights } from '../../core/rights';
import { fakeConfig, item, limitedConfig, loadConfig, mockApi, testProviders } from '../../../testing/fakes';
import { greyedIds, usableIds } from '../../../testing/menus';
import { ItemMenu } from '../../files/commands/item-menu';
import { MenuEntry } from '../../menus/context-menu';
import { ListingStore } from '../listing.store';
import { SidebarService } from '../sidebar/sidebar.service';
import { ViewerMenu, ViewerMenuSource } from './viewer-menu';

const photo = item('Media/beach.jpg', { kind: 'image', size: 2048 });
const clip = item('Media/clip.mp4', { kind: 'video', size: 4096 });

function listing(items: LibraryItem[], extra: Partial<DirectoryListing> = {}): DirectoryListing {
    return {
        path: 'Media',
        name: 'Media',
        parentPath: '',
        items,
        offset: 0,
        limit: 100,
        total: items.length,
        directoryCount: 0,
        fileCount: items.length,
        ...extra,
    };
}

async function setUp(config = fakeConfig(), extra: Partial<DirectoryListing> = {}): Promise<ListingStore> {
    const api = mockApi();
    TestBed.configureTestingModule({ providers: testProviders(api) });
    await loadConfig(api, config);
    const store = TestBed.inject(ListingStore);
    vi.spyOn(TestBed.inject(SidebarService), 'refresh').mockImplementation(() => {});
    api.siblings.mockResolvedValue({ path: 'Media', previous: null, next: null, position: 1, count: 1 });
    api.browse.mockResolvedValue(listing([photo, clip], extra));
    store.route.set({ path: 'Media', q: '', sort: '', desc: false });
    await store.load();
    return store;
}

function source(shown: LibraryItem, changes: Partial<ViewerMenuSource> = {}): ViewerMenuSource {
    return {
        item: shown,
        playerEntries: [],
        zoomed: false,
        zoomable: false,
        playing: false,
        external: false,
        fileUrl: null,
        zoomIn: vi.fn(),
        zoomOut: vi.fn(),
        popOut: vi.fn(),
        slideshow: false,
        toggleSlideshow: vi.fn(),
        copyTimeLink: vi.fn(),
        openExternal: vi.fn(),
        close: vi.fn(() => true),
        ...changes,
    };
}

/** The viewer's menu, without its own entries (the "view" group). */
function itemPart(entries: MenuEntry[]): MenuEntry[] {
    return entries.filter((entry) => entry.group !== 'view');
}

afterEach(() => {
    TestBed.resetTestingModule();
    vi.restoreAllMocks();
});

describe('ViewerMenu', () => {
    it('has the item menu of the file alone, without Open, after its own entries', async () => {
        const store = await setUp();
        store.select(photo, true);
        store.select(clip, true);
        const viewer = TestBed.inject(ViewerMenu);

        for (const shown of [photo, clip]) {
            const entries = viewer.entries(source(shown, { zoomable: true }));
            const expected = TestBed.inject(ItemMenu)
                .entries(shown, true)
                .filter((entry) => entry.id !== 'open');
            expect(itemPart(entries).map((entry) => [entry.id, entry.group])).toEqual(
                expected.map((entry) => [entry.id, entry.group]),
            );
            expect(entries[0].group).toBe('view');
        }
        // The selection of two isn't what the viewer's menu acts on: Rename is the file's, not the batch rename.
        expect(viewer.entries(source(photo)).find((entry) => entry.id === 'rename')!.disabled).toBeFalsy();
    });

    it('starts the slideshow, or stops it while it plays, with its key', async () => {
        await setUp();
        const viewer = TestBed.inject(ViewerMenu);
        const shown = source(photo);

        const start = viewer.entries(shown).find((entry) => entry.id === 'slideshow')!;
        const stop = viewer.entries({ ...shown, slideshow: true }).find((entry) => entry.id === 'slideshow')!;
        start.run!();

        expect([start.label, start.shortcut, start.group]).toEqual(['Slideshow', 'P', 'view']);
        expect(stop.label).toBe('Stop the slideshow');
        expect(shown.toggleSlideshow).toHaveBeenCalledTimes(1);
    });

    it('greys out what the rights forbid there, as the item menu does', async () => {
        await setUp(limitedConfig([Rights.browse, Rights.viewFiles]));
        const entries = TestBed.inject(ViewerMenu).entries(source(photo));
        const items = TestBed.inject(ItemMenu).entries(photo, true);

        expect(greyedIds(entries)).toEqual(greyedIds(items));
        expect(greyedIds(entries)).toEqual(expect.arrayContaining(['rename', 'delete']));
        expect(usableIds(itemPart(entries))).toEqual(usableIds(items).filter((id) => id !== 'open'));
    });

    it('greys out the changes a folder on a read-only disk refuses', async () => {
        await setUp(fakeConfig(), { readOnly: 'diskReadOnly' });
        const entries = TestBed.inject(ViewerMenu).entries(source(photo));

        expect(greyedIds(entries)).toEqual(expect.arrayContaining(['rename', 'moveTo', 'delete']));
    });

    it("shows only the keys the viewer handles, and closes before showing the file's folder", async () => {
        await setUp();
        const close = vi.fn(() => true);
        const entries = TestBed.inject(ViewerMenu).entries(source(photo, { close }));

        const keys: Record<string, string> = {
            editPicture: 'E',
            tags: 'T',
            cut: 'Ctrl+X',
            copy: 'Ctrl+C',
            rename: 'F2',
            delete: 'Del',
            properties: 'Alt+Enter',
        };
        const shown = entries.filter((entry) => entry.group !== 'view');
        expect(shown.map((entry) => [entry.id, entry.shortcut])).toEqual(
            shown.map((entry) => [entry.id, keys[entry.id]]),
        );
        expect(shown.filter((entry) => entry.shortcut).length).toBeGreaterThanOrEqual(5);
        const openFolder = entries.find((entry) => entry.id === 'openFolder');
        if (openFolder) {
            openFolder.run!();
            expect(close).toHaveBeenCalled();
        }
    });

    it("opens the file's page as it is shown in a new tab", async () => {
        await setUp();
        const entries = TestBed.inject(ViewerMenu).entries(source(photo, { fileUrl: 'view?path=x&asArchive=1' }));

        expect(entries.find((entry) => entry.id === 'newTab')!.href).toBe('view?path=x&asArchive=1');
    });
});

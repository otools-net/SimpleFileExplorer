import { TestBed } from '@angular/core/testing';
import { DirectoryListing, FileDetails, LibraryItem } from '../../core/models/models';
import { Rights } from '../../core/rights';
import {
    ApiMock,
    fakeConfig,
    item,
    limitedConfig,
    loadConfig,
    mockApi,
    settle,
    tag,
    testProviders,
} from '../../../testing/fakes';
import { ListingStore } from '../listing.store';
import { SidebarService } from '../sidebar/sidebar.service';
import { DetailsPanelComponent } from './details-panel.component';
import { clampWidth, DETAILS_WIDTH, DetailsPanel } from './details-panel.service';
import { selectionHolds, selectionSize } from './details-texts';

let api: ApiMock;
let store: ListingStore;

const folder = item('Media/Holidays', { kind: 'directory' });
const photo = item('Media/beach.jpg', { size: 2_000_000, tags: [tag('Sea')] });
const notes = item('Media/notes.txt', { size: 1_000_000 });

function listing(items: LibraryItem[]): DirectoryListing {
    return {
        path: 'Media',
        name: 'Media',
        parentPath: '',
        breadcrumbs: [],
        items,
        offset: 0,
        limit: 100,
        total: items.length,
        directoryCount: 1,
        fileCount: items.length - 1,
    } as DirectoryListing;
}

function details(of: LibraryItem, overrides: Partial<FileDetails> = {}): FileDetails {
    return {
        item: of,
        details: {
            path: of.path,
            name: of.name,
            isFolder: of.kind === 'directory',
            size: of.size,
            created: null,
            modified: '2025-06-07T08:09:10Z',
            accessed: null,
            hidden: false,
            readOnly: false,
            isLink: false,
        },
        canChecksum: true,
        versions: null,
        shares: null,
        photo: null,
        ...overrides,
    };
}

async function panel(rights?: string[]) {
    api = mockApi();
    TestBed.configureTestingModule({ providers: testProviders(api) });
    await loadConfig(api, rights ? limitedConfig(rights) : fakeConfig());
    store = TestBed.inject(ListingStore);
    vi.spyOn(TestBed.inject(SidebarService), 'refresh').mockImplementation(() => {});
    api.browse.mockResolvedValue(listing([folder, photo, notes]));
    api.fileDetails.mockImplementation(async (path: string) =>
        details([folder, photo, notes].find((one) => one.path === path) ?? item(path, { kind: 'directory' })),
    );
    store.route.set({ path: 'Media', q: '', sort: '', desc: false });
    await store.load();
    const fixture = TestBed.createComponent(DetailsPanelComponent);
    const element = fixture.nativeElement as HTMLElement;
    const show = async () => {
        fixture.detectChanges();
        await settle(200);
        fixture.detectChanges();
        await fixture.whenStable();
        fixture.detectChanges();
    };
    await show();
    return { element, show };
}

afterEach(() => {
    vi.restoreAllMocks();
    localStorage.clear();
});

describe('DetailsPanelComponent', () => {
    it('shows the folder listed when nothing is selected, then the item selected', async () => {
        const { element, show } = await panel();

        expect(api.fileDetails.mock.calls.map((call) => call[0])).toEqual(['Media']);
        expect(element.querySelector('.details-title')?.textContent).toContain('Media');
        expect(element.textContent).toContain('What it holds');

        store.select(photo, true);
        await show();

        expect(api.fileDetails.mock.calls.at(-1)?.[0]).toBe('Media/beach.jpg');
        expect(element.querySelector('.details-title')?.textContent).toContain('beach.jpg');
        expect(element.querySelector('sfe-details-tags')?.textContent).toContain('Sea');
        expect(element.querySelector('sfe-viewer-marks')).not.toBeNull();
    });

    it('asks once when the selection moves quickly', async () => {
        const { show } = await panel();
        api.fileDetails.mockClear();

        store.select(photo, true);
        TestBed.tick();
        store.clearSelection();
        store.select(notes, true);
        await show();

        expect(api.fileDetails.mock.calls.map((call) => call[0])).toEqual(['Media/notes.txt']);
    });

    it('sums up several items selected without asking the server', async () => {
        const { element, show } = await panel();
        api.fileDetails.mockClear();

        store.select(photo, true);
        store.select(notes, true);
        store.select(folder, true);
        await show();

        expect(api.fileDetails).not.toHaveBeenCalled();
        expect(element.querySelector('.details-title')?.textContent).toContain('3 items selected');
        expect(element.textContent).toContain('2 files and 1 folder');
        expect(element.textContent).toContain('The files take up 2.9 MB.');
    });

    it('shows versions and public links with their buttons, and no tag box without the right', async () => {
        const { element, show } = await panel([Rights.browse, Rights.viewFiles, Rights.viewTags]);
        api.fileDetails.mockResolvedValue(details(photo, { versions: 2, shares: 1 }));

        store.select(photo, true);
        await show();

        expect(element.querySelector('.details-versions')?.textContent).toContain('2 versions');
        expect(element.querySelector('.details-shares')?.textContent).toContain('Shared by you in 1 public link');
        expect(element.querySelector('sfe-tag-picker')).toBeNull();
    });

    it('says why the details could not be read', async () => {
        const { element, show } = await panel();
        api.fileDetails.mockRejectedValue(new Error('Gone.'));

        store.select(notes, true);
        await show();

        expect(element.querySelector('.form-error')?.textContent).toContain('Gone.');
    });
});

describe('DetailsPanel', () => {
    it('keeps its state and width per browser, within bounds, and only on large screens', () => {
        TestBed.configureTestingModule({ providers: testProviders(mockApi()) });
        const details = TestBed.inject(DetailsPanel);

        details.setOpen(true);
        details.resize(10_000, true);

        expect(localStorage.getItem('sfe.details')).toBe('open');
        expect(details.width()).toBe(DETAILS_WIDTH.max);
        expect(localStorage.getItem('sfe.details.width')).toBe(String(DETAILS_WIDTH.max));
        expect(clampWidth(12.4)).toBe(DETAILS_WIDTH.min);
        details.narrowScreen.set(true);
        expect(details.shown()).toBe(false);
    });
});

describe('details texts', () => {
    it('names only what the selection holds', () => {
        expect(selectionHolds([photo, notes])).toBe('2 files');
        expect(selectionHolds([folder])).toBe('1 folder');
        expect(selectionSize([folder])).toBe('');
    });
});

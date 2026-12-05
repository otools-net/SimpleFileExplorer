import { TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { DirectoryListing, LibraryItem } from '../../core/models/models';
import { FileTagsDialog } from '../../tags/file-tags.dialog';
import { FilesTagsDialog } from '../../tags/files-tags.dialog';
import { ApiMock, fakeConfig, item, loadConfig, mockApi, settle, testProviders } from '../../../testing/fakes';
import { OverflowRowDirective } from '../../menus/overflow-row';
import { Dialogs } from '../dialogs.service';
import { ListingStore } from '../listing.store';
import { SelectionBarComponent } from '../selection-bar.component';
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

describe('SelectionBarComponent', () => {
    const a = item('a.jpg');
    const b = item('b.mp4');
    let fileTags: { open: ReturnType<typeof vi.fn> };
    let filesTags: { open: ReturnType<typeof vi.fn> };

    beforeEach(async () => {
        await setUp();
        fileTags = { open: vi.fn() };
        filesTags = { open: vi.fn() };
        TestBed.inject(Dialogs).fileTags.set(fileTags as unknown as FileTagsDialog);
        TestBed.inject(Dialogs).filesTags.set(filesTags as unknown as FilesTagsDialog);
    });

    async function bar() {
        const fixture = TestBed.createComponent(SelectionBarComponent);
        await fixture.whenStable();
        return fixture;
    }

    const button = (element: HTMLElement, label: string) =>
        [...element.querySelectorAll<HTMLButtonElement>('button')].find((b) => b.textContent!.trim() === label)!;

    it('is hidden without a selection', async () => {
        await list([a, b]);
        const fixture = await bar();

        expect(fixture.nativeElement.hidden).toBe(true);
    });

    it('counts the selection, folders and files, and disables "Select all" once everything is', async () => {
        await list([item('Folder', { kind: 'directory' }), a, b]);
        const fixture = await bar();
        store.select(a, true);
        await settle();

        const element: HTMLElement = fixture.nativeElement;
        expect(element.hidden).toBe(false);
        expect(element.querySelector('.selection-count')!.textContent).toBe('1 file selected');
        expect(button(element, 'Select all').title).toBe('Select every file and folder listed (Ctrl+A).');

        button(element, 'Select all').click();
        await settle();
        expect(element.querySelector('.selection-count')!.textContent).toBe('1 folder and 2 files selected');
        expect(button(element, 'Select all').disabled).toBe(true);
        expect(button(element, 'Tags').title).toContain('selected folders are left out');
    });

    it('says "Select all" only takes the items loaded so far', async () => {
        await list([a, b], true);
        const fixture = await bar();
        store.select(a, true);
        await settle();

        expect(button(fixture.nativeElement, 'Select all').title).toContain('the 2 items loaded so far');
    });

    it('offers Rename for one item or several together, and Tags only with files selected', async () => {
        const folder = item('Folder', { kind: 'directory' });
        await list([folder, a, b]);
        const rename = vi.fn();
        const batch = vi.fn();
        TestBed.inject(Dialogs).name.set({ rename } as never);
        TestBed.inject(Dialogs).batchRename.set({ open: batch } as never);
        const fixture = await bar();
        const element: HTMLElement = fixture.nativeElement;
        store.select(folder, true);
        await settle();

        expect(button(element, 'Tags')).toBeUndefined();
        button(element, 'Rename').click();
        expect(rename).toHaveBeenCalledWith(folder);

        store.select(a, true);
        await settle();
        button(element, 'Rename').click();
        expect(batch).toHaveBeenCalledWith([folder, a]);
        expect(button(element, 'Tags')).toBeDefined();
    });

    it('tags one file in its own dialog and several in the shared one', async () => {
        await list([a, b]);
        const fixture = await bar();
        store.select(a, true);
        await settle();

        button(fixture.nativeElement, 'Tags').click();
        expect(fileTags.open).toHaveBeenCalledWith(a);

        store.select(b, true);
        await settle();
        button(fixture.nativeElement, 'Tags').click();
        expect(filesTags.open).toHaveBeenCalledWith([a, b]);
    });

    it('clears the selection', async () => {
        await list([a, b]);
        const fixture = await bar();
        store.selectAll();
        await settle();

        fixture.nativeElement.querySelector('[aria-label="Clear the selection"]').click();
        await settle();

        expect(store.selection().size).toBe(0);
        expect(fixture.nativeElement.hidden).toBe(true);
    });
});

describe('SelectionBarComponent on a narrow screen', () => {
    let dockWidth = 2000;
    const offsetWidth = Object.getOwnPropertyDescriptor(HTMLElement.prototype, 'offsetWidth')!;
    const clientWidth = Object.getOwnPropertyDescriptor(Element.prototype, 'clientWidth')!;

    /**
     * jsdom has no layout: the strip `dockWidth`, the long count 200, the short one 90, Select all 80, Tags 60, the
     * others 50.
     */
    function width(this: HTMLElement): number {
        const has = (name: string) => this.classList.contains(name);
        if (has('selection-dock')) return dockWidth;
        if (has('visually-hidden')) return 0;
        if (has('selection-count')) return has('selection-count-short') ? 90 : 200;
        if (this.textContent?.trim() === 'Select all') return 80;
        return has('primary') ? 60 : 50;
    }

    beforeEach(async () => {
        await setUp();
        Object.defineProperty(HTMLElement.prototype, 'offsetWidth', { configurable: true, get: width });
        Object.defineProperty(Element.prototype, 'clientWidth', { configurable: true, get: width });
        (window as { ResizeObserver?: unknown }).ResizeObserver = class {
            observe(): void {
                /* measured by update() */
            }
            unobserve(): void {
                /* nothing observed */
            }
            disconnect(): void {
                /* nothing observed */
            }
        };
    });

    afterEach(() => {
        Object.defineProperty(HTMLElement.prototype, 'offsetWidth', offsetWidth);
        Object.defineProperty(Element.prototype, 'clientWidth', clientWidth);
        delete (window as { ResizeObserver?: unknown }).ResizeObserver;
    });

    /** A folder and two files selected (every button), the bar measured in a strip `px` wide. */
    async function barAt(px: number) {
        await list([item('Folder', { kind: 'directory' }), item('a.jpg'), item('b.mp4')]);
        const fixture = TestBed.createComponent(SelectionBarComponent);
        store.selectAll();
        await settle();
        dockWidth = px;
        const row = fixture.debugElement.query(By.directive(OverflowRowDirective)).injector.get(OverflowRowDirective);
        row.update();
        await Promise.resolve();
        await settle();
        const element: HTMLElement = fixture.nativeElement;
        const items = [
            ...element.querySelectorAll<HTMLElement>('.selection-bar > :not(.visually-hidden):not(.overflow-more)'),
        ];
        const name = (item: HTMLElement) =>
            item.classList.contains('selection-count')
                ? item.className
                : item.textContent!.trim() || item.getAttribute('aria-label');
        return {
            row,
            total: items.reduce((sum, item) => sum + width.call(item), 0),
            gone: items.filter((item) => item.hasAttribute('data-overflowed')).map(name),
            kept: items.filter((item) => !item.hasAttribute('data-overflowed')).map(name),
            more: element.querySelector('.overflow-more')!.classList.contains('shown'),
        };
    }

    it('shows every button when there is room', async () => {
        const bar = await barAt(2000);
        expect(bar.gone).toEqual([]);
        expect(bar.more).toBe(false);
    });

    it('shortens the count first, with no "⋯" for it', async () => {
        const total = (await barAt(2000)).total;
        TestBed.resetTestingModule();
        await setUp();
        const bar = await barAt(total - 1);
        expect(bar.gone).toEqual(['selection-count']);
        expect(bar.more).toBe(false);
    });

    it('then moves the buttons into "⋯" from the right; Clear, the count, Select all and Tags stay', async () => {
        const bar = await barAt(100);
        expect(bar.kept).toEqual([
            'Clear the selection',
            'selection-count selection-count-short',
            'Select all',
            'Tags',
        ]);
        expect(bar.more).toBe(true);
        expect(
            bar.row
                .target()
                .entries()
                .map((entry) => entry.id),
        ).toEqual(
            bar.gone.slice(1).map(
                (label) =>
                    ({
                        'Quick links': 'quickLink',
                        'Add to favourites': 'favourite',
                        Rename: 'rename',
                        Delete: 'delete',
                        'Move to…': 'moveTo',
                        'Copy to…': 'copyTo',
                        Download: 'download',
                    })[label as string],
            ),
        );
        expect(bar.gone.slice(1)).toContain('Download');
    });

    it('takes Download out first', async () => {
        const total = (await barAt(2000)).total;
        TestBed.resetTestingModule();
        await setUp();
        // Without the long count (200) and with the "⋯" (50) it is still 1 px too wide: the rightmost button that may
        // leave goes.
        const bar = await barAt(total - 200 + 50 - 1);
        expect(bar.gone).toEqual(['selection-count', 'Download']);
        expect(bar.more).toBe(true);
    });
});

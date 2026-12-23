import { TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { DirectoryListing, LibraryItem } from '../../core/models/models';
import { FileTagsDialog } from '../../tags/file-tags.dialog';
import { FilesTagsDialog } from '../../tags/files-tags.dialog';
import { ApiMock, fakeConfig, item, loadConfig, mockApi, settle, testProviders } from '../../../testing/fakes';
import { ContextMenu } from '../../menus/context-menu';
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
    /** The entries of the bar's "⋯" menu, opened by its button. */
    const more = (element: HTMLElement) => {
        const menu = TestBed.inject(ContextMenu);
        menu.close();
        element.querySelector<HTMLButtonElement>('.selection-more')!.click();
        return menu.open()!.target.entries();
    };
    const entry = (element: HTMLElement, id: string) => more(element).find((each) => each.id === id);

    it('is hidden without a selection', async () => {
        await list([a, b]);
        const fixture = await bar();

        expect(fixture.nativeElement.hidden).toBe(true);
    });

    it('names three actions, and puts the others and "Select all" in its "⋯"', async () => {
        await list([item('Folder', { kind: 'directory' }), a, b]);
        const fixture = await bar();
        store.select(a, true);
        await settle();

        const element: HTMLElement = fixture.nativeElement;
        expect(element.hidden).toBe(false);
        expect(element.querySelector('.selection-count')!.textContent).toBe('1 file selected');
        expect(
            [...element.querySelectorAll('.selection-bar > button')].map(
                (each) => each.textContent!.trim() || each.getAttribute('aria-label'),
            ),
        ).toEqual(['Download', 'Move to…', 'Delete', 'More actions', 'Clear the selection']);
        expect(more(element).map((each) => each.id)).toEqual([
            'selectAll',
            'tags',
            'favourite',
            'quickLink',
            'rename',
            'copyTo',
        ]);
        expect(entry(element, 'selectAll')!.title).toBe('Select every file and folder listed (Ctrl+A).');

        entry(element, 'selectAll')!.run!();
        await settle();
        expect(element.querySelector('.selection-count')!.textContent).toBe('1 folder and 2 files selected');
        expect(entry(element, 'selectAll')!.disabled).toBe(true);
        expect(entry(element, 'tags')!.title).toContain('selected folders are left out');
    });

    it('says "Select all" only takes the items loaded so far', async () => {
        await list([a, b], true);
        const fixture = await bar();
        store.select(a, true);
        await settle();

        expect(entry(fixture.nativeElement, 'selectAll')!.title).toContain('the 2 items loaded so far');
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

        expect(entry(element, 'tags')).toBeUndefined();
        entry(element, 'rename')!.run!();
        expect(rename).toHaveBeenCalledWith(folder);

        store.select(a, true);
        await settle();
        entry(element, 'rename')!.run!();
        expect(batch).toHaveBeenCalledWith([folder, a]);
        expect(entry(element, 'tags')).toBeDefined();
    });

    it('tags one file in its own dialog and several in the shared one', async () => {
        await list([a, b]);
        const fixture = await bar();
        store.select(a, true);
        await settle();

        entry(fixture.nativeElement, 'tags')!.run!();
        expect(fileTags.open).toHaveBeenCalledWith(a);

        store.select(b, true);
        await settle();
        entry(fixture.nativeElement, 'tags')!.run!();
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

    /** jsdom has no layout: the strip `dockWidth`, the long count 200, the short one 90, a divider 9, the others 50. */
    function width(this: HTMLElement): number {
        const has = (name: string) => this.classList.contains(name);
        if (has('selection-dock')) return dockWidth;
        if (has('visually-hidden')) return 0;
        if (has('selection-count')) return has('selection-count-short') ? 90 : 200;
        return has('selection-divider') ? 9 : 50;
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
            ...element.querySelectorAll<HTMLElement>('.selection-bar > :not(.visually-hidden):not(.selection-divider)'),
        ];
        const name = (item: HTMLElement) =>
            item.classList.contains('selection-count')
                ? item.className
                : item.textContent!.trim() || item.getAttribute('aria-label');
        return {
            row,
            total: [...element.querySelectorAll<HTMLElement>('.selection-bar > *')].reduce(
                (sum, item) => sum + width.call(item),
                0,
            ),
            gone: items.filter((item) => item.hasAttribute('data-overflowed')).map(name),
            kept: items.filter((item) => !item.hasAttribute('data-overflowed')).map(name),
        };
    }

    it('shows every button when there is room', async () => {
        const bar = await barAt(2000);
        expect(bar.gone).toEqual([]);
    });

    it('shortens the count first', async () => {
        const total = (await barAt(2000)).total;
        TestBed.resetTestingModule();
        await setUp();
        const bar = await barAt(total - 1);
        expect(bar.gone).toEqual(['selection-count']);
    });

    it('then moves the named actions into "⋯" from the right; the count, "⋯" and Clear stay', async () => {
        const bar = await barAt(100);
        expect(bar.kept).toEqual(['selection-count selection-count-short', 'More actions', 'Clear the selection']);
        expect(bar.gone).toEqual(['selection-count', 'Download', 'Move to…', 'Delete']);
        // In the "⋯", first, before the actions that have no button.
        expect(
            bar.row
                .target()
                .entries()
                .map((entry) => entry.id),
        ).toEqual(['download', 'moveTo', 'delete']);
    });

    it('takes Delete out first', async () => {
        const total = (await barAt(2000)).total;
        TestBed.resetTestingModule();
        await setUp();
        // Without the long count (200) it is still 1 px too wide: the rightmost action that may leave goes.
        const bar = await barAt(total - 200 - 1);
        expect(bar.gone).toEqual(['selection-count', 'Delete']);
    });
});

import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import {
    ALL_RIGHTS,
    ApiMock,
    item,
    limitedConfig,
    loadConfig,
    mockApi,
    settle,
    testProviders,
} from '../../../testing/fakes';
import { MenuEntry } from '../../menus/menu-target';
import { FolderMenu } from '../../library/folder-menu';
import { Shortcuts } from '../shortcuts.service';
import { CommandPaletteComponent } from './command-palette.component';
import { foldersOf, lookupQuery } from './folder-lookup';
import { menuActions, PaletteItem, PaletteKind } from './palette-item';
import { matchItems } from './palette-match';

const line = (kind: PaletteKind, label: string, detail?: string): PaletteItem => ({
    kind,
    label,
    detail,
    icon: 'folder',
    run: () => {},
});
const entry = (label: string, more: Partial<MenuEntry> = {}): MenuEntry => ({
    id: label,
    label,
    icon: 'file',
    title: label,
    run: () => {},
    ...more,
});

describe('matchItems', () => {
    it('keeps the lines holding every word, labels first, in the order of the kinds', () => {
        const items = [
            line('action', 'Compress…'),
            line('link', 'Photos', '/Media/Holiday photos'),
            line('admin', 'Holiday photos settings'),
            line('found', 'Holiday photos', '/Media/Holiday photos'),
            line('link', 'Music'),
        ];

        expect(matchItems(items, 'holiday PHOTOS').map((item) => item.label)).toEqual([
            'Photos',
            'Holiday photos',
            'Holiday photos settings',
        ]);
    });

    it('lists every line for an empty box, each kind cut to its limit', () => {
        const actions = Array.from({ length: 20 }, (_, index) => line('action', `Action ${index}`));

        expect(matchItems(actions, ' ')).toHaveLength(12);
    });
});

describe('menuActions', () => {
    it('leaves out greyed entries, lists submenus under their name and opens new-tab links', () => {
        const open = vi.spyOn(window, 'open').mockReturnValue(null);
        const entries = [
            entry('Delete…', { disabled: true }),
            entry('Archive', { run: undefined, submenu: () => [entry('Compress…')] }),
            entry('Open in new tab', { run: undefined, href: 'view?path=a', newTab: true }),
            entry('Nothing', { run: undefined }),
        ];

        const actions = menuActions(entries);
        actions[1].run();

        expect(actions.map((action) => action.label)).toEqual(['Archive › Compress…', 'Open in new tab']);
        expect(open).toHaveBeenCalledWith('view?path=a', '_blank', 'noopener');
        open.mockRestore();
    });
});

describe('the folder lookup', () => {
    it('searches the paths, and leaves the search syntax alone', () => {
        expect(lookupQuery('holiday 2020')).toBe('*holiday 2020');
        expect(lookupQuery('a')).toBeNull();
        expect(lookupQuery('t:beach')).toBeNull();
        expect(lookupQuery('-cats')).toBeNull();
    });

    it('takes from each file the highest folder whose path holds every word', () => {
        const paths = [
            'Media/Holiday 2020/Day 1/a.jpg',
            'Media/Holiday 2020/b.jpg',
            'Media/Holiday/2020.jpg',
            'Other/Holidays 2020 sorted/c.jpg',
        ];

        expect(foldersOf(paths, 'holiday 2020', 8)).toEqual(['Media/Holiday 2020', 'Other/Holidays 2020 sorted']);
        expect(foldersOf(paths, 'holiday 2020', 1)).toEqual(['Media/Holiday 2020']);
    });
});

describe('CommandPaletteComponent', () => {
    let api: ApiMock;

    async function open(): Promise<HTMLElement> {
        const fixture = TestBed.createComponent(CommandPaletteComponent);
        fixture.detectChanges();
        await settle();
        fixture.detectChanges();
        return fixture.nativeElement as HTMLElement;
    }

    const labels = (root: HTMLElement) =>
        [...root.querySelectorAll('.command-palette-label')].map((label) => label.textContent?.trim());
    const box = (root: HTMLElement) => root.querySelector<HTMLInputElement>('.command-palette-box')!;
    const key = (root: HTMLElement, name: string) =>
        box(root).dispatchEvent(new KeyboardEvent('keydown', { key: name, bubbles: true, cancelable: true }));

    beforeEach(async () => {
        api = mockApi();
        api.quickLinks.mockResolvedValue([
            { id: 1, path: 'Media/Photos', name: 'Photos', kind: 'directory', extension: null, exists: true },
        ]);
        api.recentFiles.mockResolvedValue([
            { path: 'Media/Music/a.mp3', name: 'a.mp3', kind: 'audio', extension: '.mp3', openedAt: '', exists: true },
        ]);
        api.search.mockResolvedValue({
            query: '',
            path: '',
            items: [item('Media/Holiday 2020/a.jpg')],
            limit: 100,
            hasMore: false,
            next: null,
        });
        TestBed.configureTestingModule({ providers: testProviders(api) });
        await loadConfig(api, limitedConfig(ALL_RIGHTS));
        HTMLDialogElement.prototype.showModal ??= function (this: HTMLDialogElement) {
            this.open = true;
        };
        document.body.append(document.createElement('sfe-library-page'));
        vi.spyOn(TestBed.inject(FolderMenu), 'entries').mockReturnValue([entry('New folder…'), entry('Refresh')]);
    });

    afterEach(() => {
        document.querySelectorAll('sfe-library-page').forEach((element) => element.remove());
        vi.useRealTimers();
        vi.restoreAllMocks();
    });

    it('lists the quick links, the recent folders and the actions of the folder', async () => {
        const root = await open();

        expect(labels(root)).toEqual(['Photos', 'Music', 'New folder…', 'Refresh']);
    });

    it('finds folders of the index after a pause, then offers a search of the words', async () => {
        const root = await open();
        box(root).value = 'holiday';
        box(root).dispatchEvent(new Event('input'));
        await settle(300);
        TestBed.tick();

        expect(api.search).toHaveBeenCalledWith(
            expect.objectContaining({ q: '*holiday', limit: 100 }),
            expect.anything(),
        );
        expect(labels(root)).toEqual(['Holiday 2020', 'Search for “holiday”']);
    });

    it('moves with the arrows and runs the line chosen with Enter, closing first', async () => {
        const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
        const root = await open();

        key(root, 'ArrowDown');
        key(root, 'ArrowDown');
        key(root, 'ArrowUp');
        TestBed.tick();
        const chosen = root.querySelector('[aria-selected="true"]')?.textContent;
        key(root, 'Enter');

        expect(chosen).toContain('Music');
        expect(root.querySelector('dialog')?.open).toBe(false);
        expect(navigate).toHaveBeenCalledWith(['/'], { queryParams: expect.objectContaining({ path: 'Media/Music' }) });
    });

    it('tells Shortcuts when it closes', async () => {
        const shortcuts = TestBed.inject(Shortcuts);
        shortcuts.openPalette();
        const root = await open();

        root.querySelector('dialog')?.dispatchEvent(new Event('close'));

        expect(shortcuts.palette()).toBe(false);
    });
});

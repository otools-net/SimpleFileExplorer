import { Type } from '@angular/core';
import { entryOf } from '../../../testing/menus';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { ClientConfig } from '../../core/models/config.models';
import { DirectoryListing, LibraryItem } from '../../core/models/models';
import type { ScopeTagsDialog } from '../../tags/scope-tags.dialog';
import { ApiMock, fakeConfig, item, loadConfig, mockApi, settle, tag, testProviders } from '../../../testing/fakes';
import { ContextMenu } from '../../menus/context-menu';
import { Dialogs } from '../dialogs.service';
import { ListingStore } from '../listing.store';
import { SidebarService } from '../sidebar/sidebar.service';
import { CopyPathService } from '../../core/copy-path.service';
import { ItemMenu } from '../../files/commands/item-menu';
import { FileRowComponent, FileTileComponent } from './file-tile.component';
import { FolderItemComponent } from './folder-item.component';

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

describe('FileTileComponent', () => {
    async function tileSource(view: 'grid' | 'single', singleViewOriginals: boolean): Promise<string | null> {
        await setUp(fakeConfig({ largeImageSize: 1000, singleViewOriginals }));
        store.setView(view);
        const fixture = TestBed.createComponent(FileTileComponent);
        fixture.componentRef.setInput('item', item('big.jpg', { size: 5000 }));
        await fixture.whenStable();
        return (fixture.nativeElement as HTMLElement).querySelector('img')!.getAttribute('src');
    }

    it('shows a large image through its thumbnail in the one-per-row view by default', async () => {
        expect(await tileSource('single', false)).toBe('api/v1/thumbnails/big.jpg');
    });

    it('shows the image itself in the one-per-row view when singleViewOriginals is on', async () => {
        expect(await tileSource('single', true)).toBe('api/v1/files/raw/big.jpg');
    });

    it('keeps thumbnails in the grid view when singleViewOriginals is on', async () => {
        expect(await tileSource('grid', true)).toBe('api/v1/thumbnails/big.jpg');
    });

    async function tileMeta(showResolution: boolean, overrides: Partial<LibraryItem>): Promise<string> {
        await setUp(fakeConfig({ showResolution }));
        const fixture = TestBed.createComponent(FileTileComponent);
        fixture.componentRef.setInput('item', item('photo.jpg', { size: 2048, ...overrides }));
        await fixture.whenStable();
        return (fixture.nativeElement as HTMLElement).querySelector('.meta')!.textContent!;
    }

    it('shows the resolution before the size', async () => {
        expect(await tileMeta(true, { width: 1920, height: 1080 })).toMatch(/^1920×1080 · 2 KB · /);
    });

    it('leaves the resolution out when turned off', async () => {
        expect(await tileMeta(false, { width: 1920, height: 1080 })).toMatch(/^2 KB · /);
    });

    it('leaves the resolution out when the index does not know it', async () => {
        expect(await tileMeta(true, {})).toMatch(/^2 KB · /);
    });

    async function videoTile(overrides: Partial<LibraryItem>, config = fakeConfig()): Promise<HTMLElement> {
        await setUp(config);
        const fixture = TestBed.createComponent(FileTileComponent);
        fixture.componentRef.setInput('item', item('clip.mp4', { size: 2048, ...overrides }));
        await fixture.whenStable();
        return fixture.nativeElement as HTMLElement;
    }

    it('shows the duration of a video at the bottom left of its preview, not in its details', async () => {
        const tile = await videoTile({ width: 1280, height: 720, duration: 3725.6 });
        const start = tile.querySelector('.preview .preview-marks.start')!;
        expect([...start.children].map((child) => child.className)).toEqual(['badge duration', 'trickplay-mark']);
        expect(start.querySelector('.duration')!.textContent).toBe('1:02:05');
        expect(tile.querySelector('.meta')!.textContent).toMatch(/^1280×720 · 2 KB · /);
    });

    it('keeps the duration of a video in its details when its preview cannot be shown', async () => {
        const tile = await videoTile(
            { duration: 65 },
            fakeConfig({ features: { thumbnails: false, trickplay: false } }),
        );
        expect(tile.querySelector('.duration')).toBeNull();
        expect(tile.querySelector('.meta')!.textContent).toMatch(/^1:05 · 2 KB · /);
    });

    it('shows the duration of an audio file on its placeholder, without a trickplay mark', async () => {
        await setUp();
        const fixture = TestBed.createComponent(FileTileComponent);
        fixture.componentRef.setInput('item', item('song.mp3', { kind: 'audio', size: 2048, duration: 245.3 }));
        await fixture.whenStable();
        const tile = fixture.nativeElement as HTMLElement;
        const start = tile.querySelector('.preview .preview-marks.start')!;
        expect([...start.children].map((child) => child.className)).toEqual(['badge duration']);
        expect(start.textContent).toBe('4:05');
        expect(tile.querySelector('.meta')!.textContent).toMatch(/^2 KB · /);
    });

    it('shows no duration group on an audio file whose duration is unknown', async () => {
        await setUp();
        const fixture = TestBed.createComponent(FileTileComponent);
        fixture.componentRef.setInput('item', item('song.mp3', { kind: 'audio' }));
        await fixture.whenStable();
        expect((fixture.nativeElement as HTMLElement).querySelector('.preview-marks.start')).toBeNull();
    });

    it('leaves the duration out when turned off', async () => {
        const tile = await videoTile({ duration: 65 }, fakeConfig({ showDuration: false }));
        expect(tile.querySelector('.duration')).toBeNull();
        expect(tile.querySelector('.meta')!.textContent).toMatch(/^2 KB · /);
    });

    it('leaves the duration out when the index does not know it', async () => {
        const tile = await videoTile({});
        expect(tile.querySelector('.duration')).toBeNull();
        expect(tile.querySelector('.meta')!.textContent).toMatch(/^2 KB · /);
    });

    async function tileMark(
        resolutionMark: ClientConfig['resolutionMark'],
        path: string,
        overrides: Partial<LibraryItem>,
    ): Promise<HTMLElement | null> {
        await setUp(fakeConfig({ resolutionMark }));
        const fixture = TestBed.createComponent(FileTileComponent);
        fixture.componentRef.setInput('item', item(path, overrides));
        await fixture.whenStable();
        return (fixture.nativeElement as HTMLElement).querySelector('.preview .resolution-mark');
    }

    const thresholds = { image: 1500, video: 720 };

    it('marks a photo reaching its threshold on its shorter side as high resolution', async () => {
        const mark = (await tileMark(thresholds, 'photo.jpg', { width: 1500, height: 2000 }))!;
        expect(mark.textContent).toBe('HR');
        expect(mark.classList.contains('high')).toBe(true);
        expect(mark.title).toBe('High resolution: 1500×2000 (at least 1500 pixels on the shorter side).');
    });

    it('marks a photo under its threshold as low resolution', async () => {
        const mark = (await tileMark(thresholds, 'photo.jpg', { width: 1000, height: 1000 }))!;
        expect(mark.textContent).toBe('LR');
        expect(mark.classList.contains('high')).toBe(false);
        expect(mark.title).toBe('Low resolution: 1000×1000 (under 1500 pixels on the shorter side).');
    });

    it('marks a video of the same resolution by the threshold of videos', async () => {
        const mark = (await tileMark(thresholds, 'clip.mp4', { width: 1000, height: 1000 }))!;
        expect(mark.textContent).toBe('HR');
        expect(mark.title).toBe('High resolution: 1000×1000 (at least 720 pixels on the shorter side).');
    });

    it('marks a video under its threshold as low resolution', async () => {
        expect((await tileMark(thresholds, 'clip.mp4', { width: 854, height: 480 }))!.textContent).toBe('LR');
    });

    it('shows no mark when the marks are off', async () => {
        expect(await tileMark(null, 'photo.jpg', { width: 4000, height: 3000 })).toBeNull();
    });

    it('shows no mark when the resolution is unknown', async () => {
        expect(await tileMark(thresholds, 'photo.jpg', {})).toBeNull();
    });

    it('puts the mark next to the media badge', async () => {
        await setUp(fakeConfig({ resolutionMark: { image: 1500, video: 1080 } }));
        const fixture = TestBed.createComponent(FileTileComponent);
        fixture.componentRef.setInput('item', item('clip.mp4', { width: 3840, height: 2160 }));
        await fixture.whenStable();
        const marks = (fixture.nativeElement as HTMLElement).querySelector('.preview-marks')!;
        expect([...marks.children].map((child) => child.className)).toEqual(['resolution-mark high', 'badge']);
    });
});

describe('FileRowComponent', () => {
    async function sizeCell(showResolution: boolean): Promise<HTMLElement> {
        await setUp(fakeConfig({ showResolution }));
        const fixture = TestBed.createComponent(FileRowComponent);
        fixture.componentRef.setInput('item', item('clip.mp4', { size: 2048, width: 1280, height: 720 }));
        await fixture.whenStable();
        return (fixture.nativeElement as HTMLElement).querySelector('.size')!;
    }

    it('puts the resolution under the size', async () => {
        const cell = await sizeCell(true);
        expect(cell.querySelector('.resolution')?.textContent).toBe('1280×720');
        expect(cell.textContent).toBe('2 KB1280×720');
    });

    it('leaves it out when turned off', async () => {
        expect((await sizeCell(false)).querySelector('.resolution')).toBeNull();
    });

    it('puts the duration of a video under its resolution', async () => {
        await setUp(fakeConfig());
        const fixture = TestBed.createComponent(FileRowComponent);
        fixture.componentRef.setInput('item', item('clip.mp4', { size: 2048, width: 1280, height: 720, duration: 65 }));
        await fixture.whenStable();
        const cell = (fixture.nativeElement as HTMLElement).querySelector('.size')!;
        expect(cell.querySelector('.duration')?.textContent).toBe('1:05');
        expect(cell.textContent).toBe('2 KB1280×7201:05');
    });

    it('puts the duration of an audio file under its size', async () => {
        await setUp(fakeConfig());
        const fixture = TestBed.createComponent(FileRowComponent);
        fixture.componentRef.setInput('item', item('song.mp3', { kind: 'audio', size: 2048, duration: 245.3 }));
        await fixture.whenStable();
        const cell = (fixture.nativeElement as HTMLElement).querySelector('.size')!;
        expect(cell.querySelector('.resolution')).toBeNull();
        expect(cell.textContent).toBe('2 KB4:05');
    });

    it('marks the thumbnail high or low resolution', async () => {
        await setUp(fakeConfig({ resolutionMark: { image: 1500, video: 1080 } }));
        const fixture = TestBed.createComponent(FileRowComponent);
        fixture.componentRef.setInput('item', item('clip.mp4', { width: 1280, height: 720 }));
        await fixture.whenStable();
        expect((fixture.nativeElement as HTMLElement).querySelector('.thumb .resolution-mark')?.textContent).toBe('LR');
    });

    it('has the line a narrow list shows under the name: type, size, resolution, duration', async () => {
        await setUp(fakeConfig());
        const fixture = TestBed.createComponent(FileRowComponent);
        fixture.componentRef.setInput(
            'item',
            item('clip.mp4', { size: 2048, width: 1280, height: 720, duration: 65, extension: 'mp4' }),
        );
        await fixture.whenStable();
        const meta = (fixture.nativeElement as HTMLElement).querySelector('.row-main > .row-meta')!;
        expect(meta.querySelector('.row-meta-type')?.textContent).toBe('mp4');
        expect(meta.textContent).toBe('mp4 · 2 KB · 1280×720 · 1:05');
    });

    it('leaves the type out of that line for a file without extension', async () => {
        await setUp(fakeConfig());
        const fixture = TestBed.createComponent(FileRowComponent);
        fixture.componentRef.setInput('item', item('README', { kind: 'file', size: 13 }));
        await fixture.whenStable();
        const meta = (fixture.nativeElement as HTMLElement).querySelector('.row-meta')!;
        expect(meta.querySelector('.row-meta-type')).toBeNull();
        expect(meta.textContent).toBe('13 B');
    });
});

describe('FolderItemComponent', () => {
    beforeEach(() => setUp());

    it('is selected by its box, and by a click while something is selected (instead of opening)', async () => {
        const films = item('Films', { kind: 'directory' });
        const doc = item('notes.txt');
        await list([films, doc]);
        const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl');
        const fixture = TestBed.createComponent(FolderItemComponent);
        fixture.componentRef.setInput('item', films);
        await fixture.whenStable();
        const element: HTMLElement = fixture.nativeElement;

        element.querySelector<HTMLInputElement>('.select-box input')!.click();
        await settle();
        expect(store.isSelected('Films')).toBe(true);
        expect(element.classList.contains('selected')).toBe(true);

        element.querySelector<HTMLElement>('a.folder')!.click();
        await settle();
        expect(store.isSelected('Films')).toBe(false);
        expect(navigate).not.toHaveBeenCalled();

        store.clearSelection();
        element.querySelector<HTMLElement>('a.folder')!.click();
        await settle();
        expect(navigate).toHaveBeenCalled();
    });

    it('opens the tags of the files of the folder', async () => {
        const open = vi.fn();
        TestBed.inject(Dialogs).scopeTags.set({ open } as unknown as ScopeTagsDialog);
        const fixture = TestBed.createComponent(FolderItemComponent);
        fixture.componentRef.setInput('item', item('Media/Films', { kind: 'directory' }));
        await fixture.whenStable();

        (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.folder-tags-button')!.click();

        expect(open).toHaveBeenCalledWith({ path: 'Media/Films', recursive: false, query: null });
    });
});

describe('Items not indexed yet', () => {
    beforeEach(async () => await setUp());

    it('fades the tiles, rows and folders the index lacks, and says why in their hint', async () => {
        const make = async (type: Type<{ item: unknown }>, value: LibraryItem) => {
            const fixture = TestBed.createComponent(type);
            fixture.componentRef.setInput('item', value);
            await fixture.whenStable();
            return fixture.nativeElement as HTMLElement;
        };
        const tile = await make(FileTileComponent, item('a.jpg', { indexed: false }));
        const row = await make(FileRowComponent, item('a.jpg', { indexed: false }));
        const folder = await make(FolderItemComponent, item('Films', { kind: 'directory', indexed: false }));
        const indexed = await make(FileTileComponent, item('b.jpg', { indexed: true }));
        const searched = await make(FileTileComponent, item('c.jpg'));

        expect([tile, row, folder].map((e) => e.classList.contains('unindexed'))).toEqual([true, true, true]);
        expect(tile.querySelector('.item-link')!.getAttribute('title')).toContain('Not indexed yet');
        expect(folder.querySelector('.folder')!.getAttribute('title')).toContain('Not indexed yet');
        expect([indexed, searched].map((e) => e.classList.contains('unindexed'))).toEqual([false, false]);
        expect(indexed.querySelector('.item-link')!.getAttribute('title')).toBe('b.jpg');
    });

    it(
        'counts the indexed items of a folder over its card, or at the end of its line, ' + 'when the index knows it',
        async () => {
            const make = async (value: LibraryItem, cards: boolean) => {
                const fixture = TestBed.createComponent(FolderItemComponent);
                fixture.componentRef.setInput('item', value);
                fixture.componentRef.setInput('cards', cards);
                await fixture.whenStable();
                return fixture.nativeElement as HTMLElement;
            };
            const card = await make(item('Films', { kind: 'directory', indexed: true, indexedItems: 1234 }), true);
            const line = await make(item('Films', { kind: 'directory', indexed: true, indexedItems: 0 }), false);
            const unknown = await make(item('Films', { kind: 'directory', indexed: false }), true);

            // Over the pictures, outside the link but letting clicks through to it: the link holds its hint.
            const badge = card.querySelector('.folder-cover-marks .folder-count')!;
            expect(badge.textContent!.trim()).toBe((1234).toLocaleString());
            expect(card.querySelector('.folder')!.getAttribute('title')).toContain(
                'indexed items directly in this folder',
            );
            expect(line.querySelector('.folder > .folder-count')!.textContent!.trim()).toBe('0');
            expect(unknown.querySelector('.folder-count')).toBeNull();
        },
    );
});

describe('Context menus of listed items', () => {
    beforeEach(() => setUp());

    it("opens the item's menu on the card, and the folder's menu on a search result's folder link", async () => {
        const fixture = TestBed.createComponent(FileTileComponent);
        fixture.componentRef.setInput('item', item('Media/Trips/a.jpg', { directory: 'Media/Trips' }));
        await fixture.whenStable();
        const element: HTMLElement = fixture.nativeElement;
        const menu = TestBed.inject(ContextMenu);
        const rightClick = (on: Element) =>
            on.dispatchEvent(new MouseEvent('contextmenu', { bubbles: true, cancelable: true }));

        rightClick(element.querySelector('.item-name')!);
        expect(menu.open()?.target).toMatchObject({ kind: 'file', key: 'item:Media/Trips/a.jpg' });
        rightClick(element.querySelector('.item-folder')!);
        expect(menu.open()?.target).toMatchObject({ kind: 'folderLink', name: 'Trips' });
        expect(
            menu
                .open()
                ?.target.entries()
                .map((entry) => entry.id),
        ).toEqual(['open', 'newTab', 'playFolder', 'quickLink', 'homeFolder', 'folderAccess']);
    });

    it("opens a tag's menu on its chip, not the file's", async () => {
        const fixture = TestBed.createComponent(FileTileComponent);
        fixture.componentRef.setInput('item', item('Media/a.jpg', { tags: [tag('Beach')] }));
        await fixture.whenStable();
        const chip = (fixture.nativeElement as HTMLElement).querySelector('sfe-tag-chip')!;

        chip.dispatchEvent(new MouseEvent('contextmenu', { bubbles: true, cancelable: true }));

        expect(TestBed.inject(ContextMenu).open()?.target).toMatchObject({ kind: 'tag', name: 'Beach' });
    });
});

describe('Copied paths', () => {
    beforeEach(async () => {
        await setUp(fakeConfig({ rootPath: '/m/' }));
        Object.defineProperty(window, 'isSecureContext', { value: false, configurable: true });
        document.execCommand = vi.fn(() => true);
    });

    it('keeps only the heart, tags and ⋮ buttons on cards and rows: paths are copied from the item menu', async () => {
        const make = async (type: Type<{ item: unknown }>, value: LibraryItem) => {
            const fixture = TestBed.createComponent(type);
            fixture.componentRef.setInput('item', value);
            await fixture.whenStable();
            return fixture.nativeElement as HTMLElement;
        };
        const buttons = (element: HTMLElement) =>
            [...element.querySelectorAll('button')].map((button) =>
                button.className.split(' ').find((c) => c.endsWith('-button') && c !== 'icon-button'),
            );

        expect(buttons(await make(FileTileComponent, item('a.jpg')))).toEqual([
            'favourite-button',
            'tag-button',
            'item-menu-button',
        ]);
        expect(buttons(await make(FileRowComponent, item('a.jpg')))).toEqual([
            'favourite-button',
            'tag-button',
            'item-menu-button',
        ]);
        expect(buttons(await make(FolderItemComponent, item('Films', { kind: 'directory' })))).toEqual([
            'folder-tags-button',
            'item-menu-button',
        ]);
    });

    it('outlines the tiles, rows and folders whose path was copied, and only those', async () => {
        const make = async (type: Type<{ item: unknown }>, value: LibraryItem) => {
            const fixture = TestBed.createComponent(type);
            fixture.componentRef.setInput('item', value);
            await fixture.whenStable();
            return fixture.nativeElement as HTMLElement;
        };
        const tile = await make(FileTileComponent, item('a.jpg'));
        const row = await make(FileRowComponent, item('a.jpg'));
        const other = await make(FileTileComponent, item('b.jpg'));
        const folder = await make(FolderItemComponent, item('Films', { kind: 'directory' }));
        expect(tile.classList.contains('copied')).toBe(false);

        const menu = TestBed.inject(ItemMenu);
        const copy = (value: LibraryItem) => entryOf(menu.entries(value), 'copyPath').run();
        copy(item('a.jpg'));
        await settle();
        copy(item('Films', { kind: 'directory' }));
        await settle();

        expect(tile.classList.contains('copied')).toBe(true);
        expect(row.classList.contains('copied')).toBe(true);
        expect(folder.classList.contains('copied')).toBe(true);
        expect(other.classList.contains('copied')).toBe(false);
        expect(TestBed.inject(CopyPathService).copied().size).toBe(2);
    });
});

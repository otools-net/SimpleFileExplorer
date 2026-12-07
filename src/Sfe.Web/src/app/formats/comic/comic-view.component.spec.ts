import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ApiMock, item, loadConfig, mockApi, settle, testProviders } from '../../../testing/fakes';
import { DirectoryListing, LibraryItem } from '../../core/models/models';
import { COMIC_FORMAT } from '../formats';
import { ComicPages } from './comic.models';
import { ComicViewComponent } from './comic-view.component';
import { COMIC_FIT_KEY, COMIC_MODE_KEY, COMIC_PAGES_KEY, COMIC_RTL_KEY } from './comic-settings';

const RESUME_KEY = 'sfe.player.resume';
const KEYS = [COMIC_PAGES_KEY, COMIC_MODE_KEY, COMIC_FIT_KEY, COMIC_RTL_KEY, RESUME_KEY];

function comicPages(count: number): ComicPages {
    return {
        pages: Array.from({ length: count }, (_, i) => ({
            id: 10 + i,
            name: `Page ${i + 1}.png`,
            path: `Chapter/Page ${i + 1}.png`,
            size: 100,
        })),
        complete: true,
        needsPassword: false,
        encrypted: 0,
    };
}

describe('ComicViewComponent', () => {
    let api: ApiMock;
    let fixture: ComponentFixture<ComicViewComponent>;
    let element: HTMLElement;

    const status = () => element.querySelector('[data-page-status]')?.textContent?.trim();
    const shownPages = () =>
        [...element.querySelectorAll<HTMLImageElement>('.comic-spread img')].map((img) => img.dataset['page']);
    const stage = () => element.querySelector<HTMLElement>('[data-comic-stage]')!;

    async function stable(): Promise<void> {
        await settle();
        await fixture.whenStable();
        fixture.detectChanges();
    }

    async function show(name = 'Comics/Issue 1.cbz', more: Partial<LibraryItem> = {}): Promise<void> {
        fixture = TestBed.createComponent(ComicViewComponent);
        element = fixture.nativeElement;
        fixture.componentRef.setInput('item', item(name, { kind: 'file', ...more }));
        fixture.componentRef.setInput('format', COMIC_FORMAT);
        await stable();
        await stable();
    }

    async function key(name: string, init: KeyboardEventInit = {}): Promise<void> {
        stage().dispatchEvent(new KeyboardEvent('keydown', { key: name, bubbles: true, cancelable: true, ...init }));
        await stable();
    }

    beforeEach(async () => {
        for (const stored of KEYS) localStorage.removeItem(stored);
        api = mockApi();
        api.comicPages.mockResolvedValue(comicPages(6));
        TestBed.configureTestingModule({ providers: testProviders(api) });
        await loadConfig(api);
    });

    afterEach(() => {
        for (const stored of KEYS) localStorage.removeItem(stored);
        fixture?.destroy();
        TestBed.resetTestingModule();
    });

    it("shows a comic's pages one at a time, from the server's list, turned by the keys", async () => {
        await show();

        expect(api.comicPages).toHaveBeenCalledWith('Comics/Issue 1.cbz', expect.anything());
        expect(status()).toBe('Page 1 of 6');
        const page = element.querySelector<HTMLImageElement>('.comic-spread img')!;
        expect(page.getAttribute('src')).toMatch(/files\/comic\/page\/[\w-]+\/10\/Page%201\.png$/);

        await key('ArrowRight');
        await key('ArrowRight');
        expect(status()).toBe('Page 3 of 6');
        await vi.waitFor(() => expect(localStorage.getItem(COMIC_PAGES_KEY)).toContain('"Comics/Issue 1.cbz":3'));
        await key('ArrowLeft');
        expect(status()).toBe('Page 2 of 6');
        await key('End');
        expect(status()).toBe('Page 6 of 6');
        await key('Home');
        expect(status()).toBe('Page 1 of 6');
    });

    it('turns the other way read right to left, and by taps on the sides', async () => {
        localStorage.setItem(COMIC_RTL_KEY, '1');
        await show();
        expect(element.classList).toContain('right-to-left');

        await key('ArrowLeft');
        expect(status(), '← goes on in a manga').toBe('Page 2 of 6');
        stage().getBoundingClientRect = () => ({ left: 0, width: 300, top: 0, height: 400 }) as DOMRect;
        stage().dispatchEvent(new MouseEvent('click', { clientX: 20, bubbles: true }));
        await stable();
        expect(status()).toBe('Page 3 of 6');
        stage().dispatchEvent(new MouseEvent('click', { clientX: 280, bubbles: true }));
        stage().dispatchEvent(new MouseEvent('click', { clientX: 150, bubbles: true }));
        await stable();
        expect(status(), 'the middle turns nothing').toBe('Page 2 of 6');
    });

    it('shows the cover alone then two pages side by side, and keeps the layout', async () => {
        await show();
        const mode = element.querySelector<HTMLSelectElement>('[data-mode]')!;
        mode.value = 'double';
        mode.dispatchEvent(new Event('change'));
        await stable();

        expect(shownPages()).toEqual(['0']);
        await key('ArrowRight');
        expect(shownPages()).toEqual(['1', '2']);
        expect(status()).toBe('Pages 2–3 of 6');
        expect(localStorage.getItem(COMIC_MODE_KEY)).toBe('double');
    });

    it("opens at the account's page, reports it when left, and the last page makes it read", async () => {
        await show('Comics/Issue 1.cbz', { playback: { position: 4, duration: 6, finished: false } });
        expect(status()).toBe('Page 4 of 6');

        await key('ArrowRight');
        fixture.destroy();
        expect(api.reportPlaybackOnLeave).toHaveBeenCalledWith({
            path: 'Comics/Issue 1.cbz',
            position: 5,
            duration: 6,
            ended: false,
            place: null,
        });

        api.reportPlayback.mockResolvedValue({ path: 'Comics/Issue 1.cbz', position: 6, duration: 6, finished: true });
        await show();
        await key('End');
        expect(api.reportPlayback).toHaveBeenCalledWith(expect.objectContaining({ position: 6, ended: true }));
    });

    it('opens where this browser stopped when the account has no page', async () => {
        localStorage.setItem(COMIC_PAGES_KEY, JSON.stringify({ 'Comics/Issue 1.cbz': 5 }));
        await show();

        expect(status()).toBe('Page 5 of 6');
    });

    it("reads a folder's pictures in the listing's order, and nothing else of it", async () => {
        const listing = (items: LibraryItem[], total: number): DirectoryListing =>
            ({ path: 'Scans', name: 'Scans', items, total, offset: 0, limit: 500 }) as unknown as DirectoryListing;
        api.browse
            .mockResolvedValueOnce(
                listing(
                    [
                        item('Scans/Extras', { kind: 'directory' }),
                        item('Scans/notes.txt', { kind: 'file' }),
                        item('Scans/page 1.jpg', { kind: 'image' }),
                    ],
                    5,
                ),
            )
            .mockResolvedValueOnce(
                listing([item('Scans/page 2.jpg', { kind: 'image' }), item('Scans/raw.dng', { kind: 'image' })], 5),
            );

        await show('Scans', { kind: 'directory' });
        await stable();

        expect(api.comicPages).not.toHaveBeenCalled();
        expect(api.browse).toHaveBeenCalledWith(
            expect.objectContaining({ path: 'Scans', offset: 3, sort: 'name' }),
            expect.anything(),
        );
        expect(status()).toBe('Page 1 of 2');
        expect(element.querySelector('.comic-spread img')?.getAttribute('src')).toContain('Scans/page%201.jpg');
    });

    it('says why a comic has no pages', async () => {
        api.comicPages.mockResolvedValue({ ...comicPages(0), needsPassword: true });
        await show();

        expect(element.textContent).toContain('protected by a password');
        expect(element.querySelector('img')).toBeNull();
    });
});

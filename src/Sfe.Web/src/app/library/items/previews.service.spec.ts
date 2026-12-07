import { TestBed } from '@angular/core/testing';
import { ApiMock, fakeConfig, item, loadConfig, mockApi, testProviders } from '../../../testing/fakes';
import { ListingStore } from '../listing.store';
import { SidebarService } from '../sidebar/sidebar.service';
import { PreviewsService } from './previews.service';

let api: ApiMock;
let store: ListingStore;

async function setUp(config = fakeConfig()): Promise<void> {
    localStorage.clear();
    api = mockApi();
    TestBed.configureTestingModule({ providers: testProviders(api) });
    await loadConfig(api, config);
    store = TestBed.inject(ListingStore);
    vi.spyOn(TestBed.inject(SidebarService), 'refresh').mockImplementation(() => {});
    api.siblings.mockResolvedValue({ path: '', previous: null, next: null, position: 0, count: 0 });
}

afterEach(() => vi.restoreAllMocks());

describe('PreviewsService', () => {
    it('tries an image itself, then its thumbnail; a video only has its thumbnail', async () => {
        await setUp(fakeConfig({ largeImageSize: 1000 }));
        const previews = TestBed.inject(PreviewsService);

        expect(previews.sources(item('a b.jpg', { size: 10 }))).toEqual([
            'api/v1/files/raw/a%20b.jpg',
            'api/v1/thumbnails/a%20b.jpg',
        ]);
        expect(previews.sources(item('big.jpg', { size: 5000 }))).toEqual(['api/v1/thumbnails/big.jpg']);
        expect(previews.sources(item('v.mp4'))).toEqual(['api/v1/thumbnails/v.mp4']);
        expect(previews.sources(item('a.txt'))).toEqual([]);
    });

    it('shows office documents by the thumbnail the server takes from them', async () => {
        await setUp();
        const previews = TestBed.inject(PreviewsService);

        for (const name of ['report.docx', 'budget.xlsx', 'budget.ods', 'slides.pptx', 'letter.odt'])
            expect(previews.sources(item(name)), name).toEqual([`api/v1/thumbnails/${name}`]);
        expect(previews.sources(item('notes.pdf'))).toEqual([]);
        // Excel's binary files hold no thumbnail the server reads.
        expect(previews.sources(item('old.xls'))).toEqual([]);
    });

    it('shows design files by the thumbnail the server takes from them, SVG drawings too', async () => {
        await setUp();
        const previews = TestBed.inject(PreviewsService);

        for (const name of ['poster.psd', 'huge.PSB', 'logo.ai', 'logo.eps', 'drawing.svg'])
            expect(previews.sources(item(name)), name).toEqual([`api/v1/thumbnails/${name}`]);
    });

    it('shows comic books by their first page, which the server takes out of them', async () => {
        await setUp();
        const previews = TestBed.inject(PreviewsService);

        for (const name of ['issue1.cbz', 'manga.CBR', 'old.cb7', 'scans.cbt'])
            expect(previews.sources(item(name, { kind: 'file' })), name).toEqual([`api/v1/thumbnails/${name}`]);
        expect(previews.sources(item('backup.zip', { kind: 'file' }))).toEqual([]);
    });

    it("shows an audio file by the server's thumbnail (its cover, else its waveform), square at first", async () => {
        await setUp();
        const previews = TestBed.inject(PreviewsService);

        expect(previews.sources(item('song.mp3', { kind: 'audio' }))).toEqual(['api/v1/thumbnails/song.mp3']);
        // Square before it loads, as covers and the waveforms are: the rows don't move when it comes.
        expect(previews.shapeOf(item('song.mp3', { kind: 'audio' }))).toBe(1);
        expect(previews.shapeOf(item('wide.mp3', { kind: 'audio', width: 640, height: 480 }))).toBeCloseTo(4 / 3);
    });

    it('tries a large image itself when asked for the original', async () => {
        await setUp(fakeConfig({ largeImageSize: 1000 }));
        const previews = TestBed.inject(PreviewsService);

        expect(previews.sources(item('big.jpg', { size: 5000 }), true)).toEqual([
            'api/v1/files/raw/big.jpg',
            'api/v1/thumbnails/big.jpg',
        ]);
        expect(previews.sources(item('v.mp4'), true)).toEqual(['api/v1/thumbnails/v.mp4']);
    });

    it("shows HEIC and RAW pictures through their thumbnail, and the server's picture as the original", async () => {
        await setUp(fakeConfig({ largeImageSize: 1000 }));
        const previews = TestBed.inject(PreviewsService);
        const heic = item('IMG 1.HEIC', { kind: 'image', size: 10 });

        expect(previews.sources(heic)).toEqual(['api/v1/thumbnails/IMG%201.HEIC']);
        expect(previews.sources(heic, true)).toEqual([
            'api/v1/pictures/IMG%201.HEIC',
            'api/v1/thumbnails/IMG%201.HEIC',
        ]);
        expect(previews.sources(item('a.dng', { kind: 'image' }), true)[0]).toBe('api/v1/pictures/a.dng');
    });

    it('shows images as they are without thumbnails, and videos without a preview', async () => {
        await setUp(fakeConfig({ largeImageSize: 1000, features: { thumbnails: false, trickplay: false } }));
        const previews = TestBed.inject(PreviewsService);

        expect(previews.sources(item('big.jpg', { size: 5000 }))).toEqual(['api/v1/files/raw/big.jpg']);
        expect(previews.sources(item('v.mp4'))).toEqual([]);
    });

    it('guesses the usual shape from the known ones, not swayed by panoramas', async () => {
        await setUp();
        const previews = TestBed.inject(PreviewsService);
        const items = [item('a.jpg'), item('b.jpg'), item('c.jpg'), item('unknown.jpg')];
        previews.learn('a.jpg', 1.5);
        previews.learn('b.jpg', 1.5);
        previews.learn('c.jpg', 40);

        previews.scheduleGuess(() => items);
        await new Promise((resolve) => requestAnimationFrame(resolve));

        expect(previews.knownRatio('a.jpg')).toBe(1.5);
        expect(previews.knownRatio('unknown.jpg')).toBeNull();
        // 40 counts as 4: (1.5 × 1.5 × 4)^(1/3).
        expect(previews.ratioGuess()).toBeCloseTo(Math.cbrt(9), 3);
    });

    it('takes the shape of a file from the index until its preview tells', async () => {
        await setUp();
        const previews = TestBed.inject(PreviewsService);
        const portrait = item('p.jpg', { width: 3000, height: 4000 });

        expect(previews.shapeOf(portrait)).toBe(0.75);
        expect(previews.shapeOf(item('unmeasured.jpg'))).toBeNull();
        previews.learn('p.jpg', 0.8);
        expect(previews.shapeOf(portrait)).toBe(0.8);
    });

    it('counts the indexed shapes in its guess before any preview loaded', async () => {
        await setUp();
        const previews = TestBed.inject(PreviewsService);

        previews.scheduleGuess(() => [
            item('a.jpg', { width: 4000, height: 3000 }),
            item('b.jpg', { width: 3000, height: 4000 }),
        ]);
        await new Promise((resolve) => requestAnimationFrame(resolve));

        expect(previews.ratioGuess()).toBeCloseTo(1, 3);
    });

    it('has no guess before any preview loaded', async () => {
        await setUp();
        const previews = TestBed.inject(PreviewsService);

        previews.scheduleGuess(() => [item('a.jpg')]);
        await new Promise((resolve) => requestAnimationFrame(resolve));

        expect(previews.ratioGuess()).toBeNull();
    });
});

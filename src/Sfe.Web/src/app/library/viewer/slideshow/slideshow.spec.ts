import { signal } from '@angular/core';
import { item } from '../../../../testing/fakes';
import { LibraryItem } from '../../../core/models/models';
import { Slideshow } from './slideshow';
import { SlideshowHost } from './slideshow-host';
import { SlideshowSettings } from './slideshow-settings';

/** A viewer as the slideshow sees it: the files of a listing, one shown, the next ones found among them. */
class FakeViewer implements SlideshowHost {
    readonly item = signal<LibraryItem | null>(null);
    readonly unsupported = signal(false);
    readonly shown: string[] = [];
    readonly stageElement = document.createElement('div');
    videoElement: HTMLVideoElement | null = null;
    stopped = false;
    /** What the slideshow's component does when the file shown changes. */
    afterShow = (): void => {};

    constructor(public files: LibraryItem[]) {
        this.item.set(files[0]);
    }

    loaded = (): readonly LibraryItem[] => this.files;
    target = async (step: -1 | 1, accept: (item: LibraryItem) => boolean): Promise<LibraryItem | null> => {
        const at = this.files.findIndex((file) => file.path === this.item()?.path);
        for (let i = at + step; i >= 0 && i < this.files.length; i += step) {
            if (accept(this.files[i])) return this.files[i];
        }
        return null;
    };
    show = (shown: LibraryItem): boolean => {
        this.item.set(shown);
        this.shown.push(shown.name);
        this.afterShow();
        return true;
    };
    pictureUrls = (picture: LibraryItem): readonly string[] => [`raw/${picture.path}`];
    stage = (): HTMLElement => this.stageElement;
    video = (): HTMLVideoElement | null => this.videoElement;
    stop = (): void => {
        this.stopped = true;
    };
}

const one = item('Photos/one.jpg', { kind: 'image' });
const song = item('Photos/song.mp3', { kind: 'audio' });
const notes = item('Photos/notes.txt', { kind: 'file' });
const two = item('Photos/two.jpg', { kind: 'image' });
const clip = item('Photos/clip.mp4', { kind: 'video' });
const three = item('Photos/three.jpg', { kind: 'image' });

describe('Slideshow', () => {
    let viewer: FakeViewer;
    let settings: SlideshowSettings;
    let show: Slideshow;
    let request: ReturnType<typeof vi.fn>;
    let release: ReturnType<typeof vi.fn>;

    /** Starts the slideshow as its component does: made, then told what is shown. */
    function start(files = [one, song, notes, two, clip, three], random?: () => number): void {
        viewer = new FakeViewer(files);
        show = new Slideshow(viewer, settings, random);
        viewer.afterShow = () => show.shown();
        show.shown();
    }

    /** Lets `seconds` pass, and what they start (a step waiting for the next file) end. */
    async function wait(seconds: number): Promise<void> {
        await vi.advanceTimersByTimeAsync(seconds * 1000);
    }

    beforeEach(() => {
        vi.useFakeTimers();
        release = vi.fn().mockResolvedValue(undefined);
        request = vi.fn().mockImplementation(async () => ({ release, addEventListener: vi.fn() }));
        Object.defineProperty(navigator, 'wakeLock', { value: { request }, configurable: true });
        settings = new SlideshowSettings();
    });

    afterEach(() => {
        show.destroy();
        vi.useRealTimers();
        delete (navigator as { wakeLock?: unknown }).wakeLock;
        localStorage.clear();
    });

    it('shows the next picture after the interval, skipping audio files, documents and videos', async () => {
        start();

        await wait(4.9);
        expect(viewer.shown).toEqual([]);
        await wait(0.1);
        expect(viewer.shown).toEqual(['two.jpg']);
        await wait(5);
        expect(viewer.shown).toEqual(['two.jpg', 'three.jpg']);
    });

    it('starts over at the first picture after the last one', async () => {
        start();
        viewer.item.set(three);
        show.shown();

        await wait(5);

        expect(viewer.shown).toEqual(['one.jpg']);
    });

    it('takes the interval chosen, and this browser keeps it', async () => {
        settings.setInterval(3);
        start();

        await wait(3);

        expect(viewer.shown).toEqual(['two.jpg']);
        expect(new SlideshowSettings().interval()).toBe(3);
    });

    it('waits while paused, and plays on with a full interval', async () => {
        start();
        await wait(4);

        show.toggle();
        await wait(20);
        expect(viewer.shown).toEqual([]);
        expect(show.playing()).toBe(false);

        show.toggle();
        await wait(4);
        expect(viewer.shown).toEqual([]);
        await wait(1);
        expect(viewer.shown).toEqual(['two.jpg']);
    });

    it('steps at once with the arrows, and the interval starts over', async () => {
        start();
        await wait(4);

        await show.step(1);
        await wait(4);
        expect(viewer.shown).toEqual(['two.jpg']);

        await show.step(-1);
        expect(viewer.shown).toEqual(['two.jpg', 'one.jpg']);
    });

    it('plays a video through when videos are on, and goes on when it has finished', async () => {
        settings.toggleVideos();
        start([clip, one]);

        await wait(60);
        expect(viewer.shown).toEqual([]);

        show.videoFinished();
        await vi.advanceTimersByTimeAsync(0);
        expect(viewer.shown).toEqual(['one.jpg']);
    });

    it("shows a video that the browser can't play for the interval, as a picture", async () => {
        settings.toggleVideos();
        start([clip, one]);

        viewer.unsupported.set(true);
        show.shown();
        await wait(5);

        expect(viewer.shown).toEqual(['one.jpg']);
    });

    it('pauses the video shown with the slideshow, and plays it on with it', async () => {
        settings.toggleVideos();
        start([clip, one]);
        const video = document.createElement('video');
        const pause = vi.spyOn(video, 'pause').mockImplementation(() => {});
        const play = vi.spyOn(video, 'play').mockResolvedValue();
        Object.defineProperty(video, 'paused', { get: () => pause.mock.calls.length > play.mock.calls.length });
        viewer.videoElement = video;

        show.toggle();
        show.videoFinished();
        expect(pause).toHaveBeenCalled();
        expect(viewer.shown).toEqual([]);

        show.toggle();
        expect(play).toHaveBeenCalled();
    });

    it('keeps the screen on while it plays, and lets it go on a pause and at the end', async () => {
        start();
        await vi.advanceTimersByTimeAsync(0);
        expect(request).toHaveBeenCalledWith('screen');

        show.toggle();
        await vi.advanceTimersByTimeAsync(0);
        expect(release).toHaveBeenCalledTimes(1);

        show.toggle();
        await vi.advanceTimersByTimeAsync(0);
        show.destroy();
        await vi.advanceTimersByTimeAsync(0);
        expect(request).toHaveBeenCalledTimes(2);
        expect(release).toHaveBeenCalledTimes(2);
    });

    it('plays without the screen kept on where the browser has no wake lock', async () => {
        delete (navigator as { wakeLock?: unknown }).wakeLock;
        start();

        await wait(5);

        expect(viewer.shown).toEqual(['two.jpg']);
    });

    it('picks a random picture among those loaded in shuffle, and ← goes back to the one before', async () => {
        settings.toggleShuffle();
        start([one, two, three], () => 0.99);

        await wait(5);
        expect(viewer.shown).toEqual(['three.jpg']);

        await show.step(-1);
        expect(viewer.item()?.name).toBe('one.jpg');
    });

    it('loads the next picture while the one before is shown', () => {
        const loads: string[] = [];
        vi.spyOn(window, 'Image').mockImplementation(function (this: { src: string }) {
            const image = { decoding: '', decode: () => Promise.resolve() } as unknown as HTMLImageElement;
            Object.defineProperty(image, 'src', { set: (url: string) => loads.push(url) });
            return image;
        } as unknown as () => HTMLImageElement);

        start();

        expect(loads).toEqual(['raw/Photos/two.jpg']);
    });
});

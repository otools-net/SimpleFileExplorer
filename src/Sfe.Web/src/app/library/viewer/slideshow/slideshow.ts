import { signal } from '@angular/core';
import { LibraryItem } from '../../../core/models/models';
import { CrossFade } from './cross-fade';
import { PicturePreload } from './picture-preload';
import { ScreenWakeLock } from './screen-wake-lock';
import { SlideshowHost } from './slideshow-host';
import { slideshowAccepts } from './slideshow-items';
import { SlideshowOrder } from './slideshow-order';
import { SlideshowSettings } from './slideshow-settings';

/**
 * The slideshow's running: each picture stays for the interval, then the next one comes (`SlideshowOrder`); a video
 * (when videos are on) plays through and the next file comes when it ends. Any other way to show a file (a swipe, the
 * viewer's arrows) starts the interval over. While it plays, the screen stays on (`ScreenWakeLock`) and the next
 * picture is loaded ahead (`PicturePreload`). Made by `SlideshowComponent`.
 */
export class Slideshow {
    readonly playing = signal(true);
    private timer: ReturnType<typeof setTimeout> | undefined;
    /** Counts the steps, so that a step that waited for a page doesn't land after a newer one. */
    private stepping = 0;
    private readonly order: SlideshowOrder;
    private readonly wakeLock = new ScreenWakeLock();
    private readonly preload = new PicturePreload();
    private readonly fade = new CrossFade();

    constructor(
        private readonly host: SlideshowHost,
        private readonly settings: SlideshowSettings,
        random?: () => number,
    ) {
        this.order = new SlideshowOrder(host, {
            accept: () => slideshowAccepts(this.settings.videos()),
            shuffle: () => this.settings.shuffle(),
            random,
        });
        this.wakeLock.hold();
    }

    /** The file shown changed, or how it plays: the interval starts over (a video waits for its end instead). */
    shown(): void {
        clearTimeout(this.timer);
        if (!this.playing()) return;
        this.loadNext();
        if (this.waitsForVideo()) return;
        this.timer = setTimeout(() => void this.step(1), this.settings.interval() * 1000);
    }

    /** The video shown ended: the next file. */
    videoFinished(): void {
        if (this.playing() && this.waitsForVideo()) void this.step(1);
    }

    /** Pauses or plays on (a video shown too). */
    toggle(): void {
        if (this.playing()) this.pause();
        else this.resume();
    }

    /** Shows the next (1) or the previous (-1) file now; the interval starts over. */
    async step(direction: -1 | 1): Promise<void> {
        const turn = ++this.stepping;
        clearTimeout(this.timer);
        const target = direction > 0 ? await this.order.next() : await this.order.previous();
        if (turn !== this.stepping) return;
        if (!target || target.path === this.host.item()?.path) {
            // Nothing else to show: this one stays, for another interval.
            this.shown();
            return;
        }
        this.fade.leave(this.host.stage());
        if (!this.host.show(target)) this.shown();
    }

    /** The slideshow ends: no timer, the screen free to turn off, no picture fading. */
    destroy(): void {
        this.stepping++;
        clearTimeout(this.timer);
        this.wakeLock.destroy();
        this.preload.clear();
        this.fade.clear();
    }

    private pause(): void {
        this.playing.set(false);
        clearTimeout(this.timer);
        this.wakeLock.release();
        this.host.video()?.pause();
    }

    private resume(): void {
        this.playing.set(true);
        this.wakeLock.hold();
        const video = this.host.video();
        if (video?.paused && !video.ended) video.play().catch(() => {});
        if (video?.ended) void this.step(1);
        else this.shown();
    }

    /** A video that the slideshow plays through: the browser can play it, and videos are on. */
    private waitsForVideo(): boolean {
        const item = this.host.item();
        return item?.kind === 'video' && this.settings.videos() && !this.host.unsupported();
    }

    /** The next picture, loaded while this one is shown. */
    private loadNext(): void {
        const next: LibraryItem | null = this.order.peek();
        if (next?.kind === 'image') this.preload.load(this.host.pictureUrls(next));
    }
}

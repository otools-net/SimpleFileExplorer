import { signal } from '@angular/core';

/**
 * A large image shows its thumbnail, stretched to the stage, until the original has loaded and decoded; if the browser
 * can't show the original (e.g. TIFF), the thumbnail stays. Made by `ViewerComponent`.
 */
export class ProgressivePicture {
    /** The picture shown is large: its thumbnail first. */
    readonly progressive = signal(false);
    readonly originalReady = signal(false);
    readonly thumbnailFailed = signal(false);
    /** The original of a large image, loading behind its thumbnail. */
    private pending: HTMLImageElement | null = null;

    /** Another picture shown (`large`: its thumbnail first, while `original` downloads behind it). */
    start(large: boolean, original: () => string): void {
        this.thumbnailFailed.set(false);
        this.originalReady.set(false);
        this.progressive.set(large);
        if (large) this.load(original());
    }

    /** Moving on: stop downloading the original nobody will see. */
    stop(): void {
        this.pending?.removeAttribute('src');
        this.pending = null;
    }

    private load(url: string): void {
        const original = new Image();
        this.pending = original;
        original.src = url;
        // Rejected when the original can't be shown, or when the viewer moved on (see stop).
        original.decode().then(
            () => {
                if (this.pending === original) {
                    this.pending = null;
                    this.originalReady.set(true);
                }
            },
            () => {
                if (this.pending === original) this.pending = null;
            },
        );
    }
}

/**
 * Loads and decodes the next picture of the slideshow while the current one is shown, so that it appears at once.
 * One picture at a time. A download is never stopped: the picture loading may be the one the viewer shows now.
 */
export class PicturePreload {
    private images: HTMLImageElement[] = [];
    private urls: readonly string[] = [];

    /** Loads `urls` (a large picture's thumbnail and its original), unless they are loading already. */
    load(urls: readonly string[]): void {
        if (urls.join('\n') === this.urls.join('\n')) return;
        this.clear();
        this.urls = urls;
        this.images = urls.map((url) => {
            const image = new Image();
            image.decoding = 'async';
            image.src = url;
            // Decoded ahead where the browser can; a picture it can't show only fails here.
            image.decode?.().catch(() => {});
            return image;
        });
    }

    clear(): void {
        this.images = [];
        this.urls = [];
    }
}

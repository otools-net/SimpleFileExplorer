import { Signal, signal } from '@angular/core';
import { LibraryItem } from '../../../core/models/models';
import { ToastService } from '../../../core/feedback/toast.service';
import { ListingStore } from '../../listing.store';
import { ViewerSteps } from '../viewer-steps';
import type { SlideshowComponent } from './slideshow.component';
import { SlideshowHost } from './slideshow-host';
import { slideshowAccepts, videosInSlideshow } from './slideshow-items';

/** What the slideshow needs of the viewer (`ViewerComponent`). */
export interface ViewerSlideshowHost {
    item: Signal<LibraryItem | null>;
    unsupported: Signal<boolean>;
    steps: ViewerSteps;
    /** The slideshow's component, once loaded (by its template name: the class would be in the first download). */
    component(): SlideshowComponent | undefined;
    /** Opens the viewer on `item`, or shows it there; false when the file shown has changes the person keeps. */
    open(item: LibraryItem): boolean;
    pictureUrls(item: LibraryItem): readonly string[];
    stage(): HTMLElement;
}

/**
 * The viewer's side of the slideshow: starting it (at the file shown, or the first picture of the listing), stopping
 * it, and the host its deferred component (`SlideshowComponent`) works with. This part is in the first download; the
 * slideshow itself loads when it first starts.
 */
export class ViewerSlideshow {
    /** A slideshow is on (playing or paused). */
    readonly on = signal(false);
    readonly host: SlideshowHost;

    constructor(
        private readonly store: ListingStore,
        private readonly toasts: ToastService,
        private readonly viewer: ViewerSlideshowHost,
    ) {
        this.host = {
            item: viewer.item,
            unsupported: viewer.unsupported,
            loaded: () => this.store.stacks.files(),
            target: (step, accept) => viewer.steps.target(step, accept),
            show: (item) => viewer.open(item),
            pictureUrls: (item) => viewer.pictureUrls(item),
            stage: () => viewer.stage(),
            video: () => viewer.stage().querySelector('video'),
            stop: () => this.stop(),
        };
    }

    /** Starts the slideshow at the file shown if it shows it, else at the next file it shows, else at the first one. */
    async start(): Promise<void> {
        const accept = slideshowAccepts(videosInSlideshow());
        const shown = this.viewer.item();
        let first = shown && accept(shown) ? shown : null;
        if (!first && shown) first = await this.viewer.steps.target(1, accept);
        first ??= await this.firstLoaded(accept);
        if (!first) {
            this.toasts.show($localize`There are no pictures to show here.`);
            return;
        }
        if (this.viewer.open(first)) this.on.set(true);
    }

    /** P and the menu: starts the slideshow, or stops it. */
    toggle(): void {
        if (this.on()) this.stop();
        else void this.start();
    }

    stop(): void {
        this.on.set(false);
    }

    /** The video shown ended: the slideshow goes on. */
    videoFinished(): void {
        this.viewer.component()?.videoFinished();
    }

    /** P, Space, Esc and the arrows while the slideshow is on. */
    handleKey(event: KeyboardEvent): boolean {
        return this.on() && (this.viewer.component()?.handleKey(event) ?? false);
    }

    /** The first file of the listing that the slideshow shows, loading the next pages until one has one. */
    private async firstLoaded(accept: (item: LibraryItem) => boolean): Promise<LibraryItem | null> {
        let first = this.store.stacks.files().find(accept);
        while (!first && this.store.hasMore()) {
            if (!(await this.store.loadMore())) return null;
            first = this.store.stacks.files().find(accept);
        }
        return first ?? null;
    }
}

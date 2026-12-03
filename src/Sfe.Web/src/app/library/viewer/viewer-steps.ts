import { computed, Signal, signal } from '@angular/core';
import { LibraryItem } from '../../core/models/models';
import { formatOf } from '../../formats/formats';
import { ListingStore } from '../listing.store';

/**
 * Stepping through the files of the listing that have a viewer, from the one shown; past the last one loaded, the
 * next pages are loaded. Made by `ViewerComponent`.
 */
export class ViewerSteps {
    private readonly loadingMore = signal(false);

    /** Its place among the files the viewer steps through; -1 when it isn't one of them (opened as text). */
    readonly index = computed(() => {
        const path = this.item()?.path;
        return path === undefined ? -1 : this.store.viewable().findIndex((item) => item.path === path);
    });
    /** The viewable files loaded before and after the one shown, in listing order. */
    readonly neighbours = computed(() => ({ previous: this.nearest(-1, hasViewer), next: this.nearest(1, hasViewer) }));
    /** Nothing after the file shown, or the next page is loading. */
    readonly nextDisabled = computed(() => this.loadingMore() || (!this.neighbours().next && !this.store.hasMore()));

    /** `item` is the file shown. */
    constructor(
        private readonly store: ListingStore,
        private readonly item: Signal<LibraryItem | null>,
    ) {}

    /**
     * The file `step` away (-1: the previous one, 1: the next one, loading the next pages until one of them has a file
     * with a viewer); null when there is none, or another file was shown meanwhile. `accept`: only the files it takes
     * (the next audio file).
     */
    async target(step: number, accept: (item: LibraryItem) => boolean = hasViewer): Promise<LibraryItem | null> {
        const from = this.item()?.path;
        let target = this.nearest(step, accept);
        while (!target && step > 0 && this.store.hasMore()) {
            this.loadingMore.set(true);
            let loaded: boolean;
            try {
                loaded = await this.store.loadMore();
            } finally {
                this.loadingMore.set(false);
            }
            if (!loaded || this.item()?.path !== from) return null;
            target = this.nearest(1, accept);
        }
        return target;
    }

    /** The loaded file nearest to the one shown, `step` away from it (-1 before, 1 after), that `accept` takes. */
    private nearest(step: number, accept: (item: LibraryItem) => boolean): LibraryItem | null {
        const items = this.store.items();
        const path = this.item()?.path;
        const at = items.findIndex((item) => item.path === path);
        for (let i = at + step; at >= 0 && i >= 0 && i < items.length; i += step) {
            if (accept(items[i])) return items[i];
        }
        return null;
    }
}

/** The file has a viewer: the viewer steps through it. */
function hasViewer(item: LibraryItem): boolean {
    return Boolean(formatOf(item));
}

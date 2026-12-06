import { signal, WritableSignal } from '@angular/core';
import { LibraryItem } from '../core/models/models';
import { ListingPage } from './library.models';
import { RestoreState } from './library-route';
import { ListingItems } from './listing-items';
import { ListingPages } from './listing-pages';

/**
 * What the timeline view needs of the listing (agents/docs/features/timeline.md). Its items are one run of the search
 * by date taken, newest first, that can start at any month (`loadFrom`) and grow backwards (`prepend`) as well as
 * forwards (`ListingStore.loadMore`): the viewer and the selection read it as any listing. Made by `ListingStore`.
 */
export class ListingTimeline {
    /** Where the timeline goes back to (the history entry's state): it scrolls there once its sizes are known. */
    readonly restore = signal<RestoreState>({});
    /**
     * Loads the items before the first one loaded (the run starts at a month): the viewer calls it to step back past
     * them. Set by the timeline while it is shown; null elsewhere, or when the run starts at the newest.
     */
    readonly earlier = signal<(() => Promise<boolean>) | null>(null);

    constructor(
        private readonly generation: WritableSignal<number>,
        private readonly loaded: ListingItems,
        private readonly pages: ListingPages,
        private readonly dropLoading: () => void,
    ) {}

    /** A listing loads (`ListingStore.load`): in the timeline, `restore` is kept for it. Returns `timeline`. */
    starting(timeline: boolean, restore: RestoreState): boolean {
        if (timeline) this.restore.set(restore);
        return timeline;
    }

    /**
     * The items loaded so far are replaced by the page that starts at `after` (a month's cursor of the timeline's
     * counts; null: the newest), as if the listing had been loaded from there. False when another listing or start
     * came meanwhile, or the page failed (the items loaded then stay).
     */
    async loadFrom(after: string | null): Promise<boolean> {
        const generation = this.generation() + 1;
        this.generation.set(generation);
        this.pages.restart();
        this.dropLoading();
        let page: ListingPage;
        try {
            page = await this.pages.fetchAfter(after);
        } catch {
            return false;
        }
        if (generation !== this.generation()) return false;
        this.loaded.clear();
        this.loaded.accept(page);
        return true;
    }

    /** A page of the timeline from `after`, read without changing the items (to find what comes before them). */
    read(after: string, limit: number): Promise<ListingPage> {
        return this.pages.fetchAfter(after, limit);
    }

    /** `items`, read before the first item loaded, are put before it. */
    prepend(items: readonly LibraryItem[]): void {
        this.loaded.prepend(items);
    }
}

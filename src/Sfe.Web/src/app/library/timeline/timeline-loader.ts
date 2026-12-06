import { LibraryItem } from '../../core/models/models';
import { ListingPage } from '../library.models';
import { ListingStore } from '../listing.store';
import { TimelineLayout } from './timeline-layout';
import { JUMP_AFTER, nextNeed, TimelineRun } from './timeline-run';

/** What `TimelineLoader` reads of the timeline shown. */
export interface LoaderHost {
    layout: () => TimelineLayout | null;
    run: () => TimelineRun;
    /** The part of the timeline to show, in pixels from its top (the screen and some room around it). */
    view: () => { top: number; bottom: number };
}

/**
 * Loads what the timeline shows (agents/docs/features/timeline.md): the next page of the run, the months just before
 * it, or a new run at a month far from what is loaded. One step at a time; `schedule` asks again once things settle,
 * so dragging the scrubber across years loads only where it stops.
 */
export class TimelineLoader {
    private busy = false;
    private timer: ReturnType<typeof setTimeout> | undefined;

    constructor(
        private readonly store: ListingStore,
        private readonly host: LoaderHost,
    ) {}

    /** Loads what is needed once the scrolling has been still for a moment. */
    schedule(delay = 120): void {
        clearTimeout(this.timer);
        this.timer = setTimeout(() => void this.step(), delay);
    }

    stop(): void {
        clearTimeout(this.timer);
    }

    /**
     * Reads from the start of section `index` up to the first file loaded, and puts what came before it (the viewer
     * stepping back, a few months up). Starts a new run there when the first file isn't met within reach.
     */
    async loadBefore(index: number): Promise<boolean> {
        const layout = this.host.layout();
        const section = layout?.sections[index];
        const first = this.store.items()[0]?.path;
        if (!section || first === undefined) return false;
        const generation = this.store.generation();
        const read = await this.readUntil(section.after, first, generation);
        if (generation !== this.store.generation()) return false;
        if (read === null) return this.store.timelineRun.loadFrom(section.after);
        this.store.timelineRun.prepend(read);
        return true;
    }

    /** One step of loading, then the next one if the screen still needs more. */
    private async step(): Promise<void> {
        const layout = this.host.layout();
        if (this.busy || !layout || this.store.status() !== 'ready' || document.querySelector('dialog[open]')) return;
        const need = nextNeed(layout, this.host.run(), this.host.view(), this.store.hasMore());
        if (need.kind === 'none') return;
        this.busy = true;
        try {
            if (need.kind === 'more') await this.store.loadMore();
            else if (need.kind === 'before') await this.loadBefore(need.section);
            else await this.store.timelineRun.loadFrom(layout.sections[need.section].after);
        } finally {
            this.busy = false;
        }
        this.schedule(0);
    }

    /** The files from `after` up to (not including) the file `until`; null when it isn't met within reach. */
    private async readUntil(after: string, until: string, generation: number): Promise<LibraryItem[] | null> {
        const read: LibraryItem[] = [];
        let cursor: string | null = after;
        while (cursor !== null && read.length <= JUMP_AFTER * 2) {
            const page: ListingPage | null = await this.store.timelineRun
                .read(cursor, this.store.pageSize())
                .catch(() => null);
            if (!page || generation !== this.store.generation()) return null;
            const at = page.items.findIndex((item) => item.path === until);
            if (at >= 0) return [...read, ...page.items.slice(0, at)];
            read.push(...page.items);
            cursor = 'next' in page ? page.next : null;
        }
        return null;
    }
}

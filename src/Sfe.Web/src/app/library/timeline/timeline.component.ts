import {
    ChangeDetectionStrategy,
    Component,
    computed,
    DestroyRef,
    effect,
    ElementRef,
    inject,
    signal,
    untracked,
    ViewEncapsulation,
} from '@angular/core';
import { Api } from '../../core/api/api.service';
import { pressed } from '../../keys/key-binding';
import { EmptyStateComponent } from '../../shared/empty-state.component';
import { ChangeFeed } from '../change-feed.service';
import { FileTileComponent } from '../items/file-tile.component';
import { ListingStore } from '../listing.store';
import { TileSize } from '../items/tile-size';
import { cellsBetween } from './timeline-cells';
import { TIMELINE_KEYS } from './timeline-key-bindings';
import { cellSide, layoutTimeline, sectionAt, TimelineLayout } from './timeline-layout';
import { TimelineLoader } from './timeline-loader';
import { loadedCounts, readRun } from './timeline-run';
import { TimelineScrubberComponent } from './timeline-scrubber.component';
import { dayLabel, dayTitle, sectionCount, sectionTitle } from './timeline-texts';
import { TimelineBuckets } from './timeline.models';

/** What is drawn beyond the screen, above and below it, in screens. */
const DRAWN_AROUND = 1;

/** A phone: smaller cells, the scrubber as a thumb (`timeline.css`). */
const PHONE = '(max-width: 640px)';

/**
 * The timeline view of the listing page (agents/docs/features/timeline.md): the pictures and videos below the folder
 * (or of the search) by date taken, newest first, in month sections. Its height comes from the counts per month before
 * anything is loaded, so the scrubber reaches any month at once; only the rows on the screen are drawn, and only the
 * files around them are loaded (`TimelineLoader`). Files without a date come last.
 */
@Component({
    selector: 'sfe-timeline',
    imports: [FileTileComponent, EmptyStateComponent, TimelineScrubberComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    encapsulation: ViewEncapsulation.None,
    styleUrl: '../../../styles/timeline.css',
    host: { class: 'timeline', '(document:keydown)': 'onKeydown($event)' },
    templateUrl: './timeline.component.html',
})
export class TimelineComponent {
    protected readonly store = inject(ListingStore);
    private readonly api = inject(Api);
    /** The tile size slider: larger or smaller cells. */
    private readonly tiles = inject(TileSize);
    private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;

    protected readonly buckets = signal<TimelineBuckets | null>(null);
    protected readonly failed = signal<string | null>(null);
    private readonly width = signal(0);
    private readonly phone = signal(matchMedia(PHONE).matches);
    /** The request of the counts: a newer one cancels it. */
    private counting = new AbortController();
    /** The screen, in pixels from the top of the timeline. */
    private readonly screen = signal({ top: 0, bottom: 0 });

    private readonly keys = computed(() => this.layoutOf(new Map())?.sections.map((section) => section.key) ?? []);
    private readonly run = computed(() => readRun(this.store.items(), this.keys(), this.store.hasMore()));
    protected readonly layout = computed(() => this.layoutOf(loadedCounts(this.run())));
    /** The part drawn: the screen and a screen above and below it. */
    private readonly drawn = computed(() => {
        const { top, bottom } = this.screen();
        const room = (bottom - top) * DRAWN_AROUND;
        return { top: top - room, bottom: bottom + room };
    });
    protected readonly shown = computed(() => {
        const layout = this.layout();
        const { top, bottom } = this.drawn();
        return layout ? cellsBetween(layout, this.run(), top, bottom) : { sections: [], cells: [] };
    });
    /** Where the screen is, for the scrubber's thumb. */
    protected readonly screenTop = computed(() => this.screen().top);
    protected readonly empty = computed(() => this.buckets() !== null && this.layout()?.height === 0);

    private readonly loader = new TimelineLoader(this.store, {
        layout: () => this.layout(),
        run: () => this.run(),
        view: () => this.drawn(),
    });

    protected readonly title = sectionTitle;
    protected readonly count = sectionCount;
    protected readonly dayLabel = dayLabel;
    protected readonly dayTitle = dayTitle;

    constructor() {
        const destroyRef = inject(DestroyRef);
        this.watchSize(destroyRef);
        this.watchScroll(destroyRef);
        this.watchChanges(inject(ChangeFeed), destroyRef);
        effect(() => {
            const { path, q } = this.store.route();
            untracked(() => {
                this.buckets.set(null);
                void this.loadBuckets(path, q);
            });
        });
        effect(() => {
            this.layout();
            this.run();
            this.screen();
            this.loader.schedule();
        });
        effect(() => {
            const run = this.run();
            this.store.timelineRun.earlier.set(run.first > 0 ? () => this.loader.loadBefore(run.first - 1) : null);
        });
        destroyRef.onDestroy(() => {
            this.counting.abort();
            this.loader.stop();
            this.store.timelineRun.earlier.set(null);
        });
    }

    /** Scrolls the page so that `y` (pixels from the top of the timeline) is at the top of the screen. */
    protected seek(y: number): void {
        window.scrollTo({ top: this.top() + Math.max(0, y), behavior: 'instant' });
    }

    /** `,` and `.` move to the month after or before the one shown, `<` and `>` to the year. */
    protected onKeydown(event: KeyboardEvent): void {
        const target = event.target as Element;
        if (target.closest?.('input, select, textarea, dialog, [contenteditable]')) return;
        if (document.querySelector('dialog[open]')) return;
        const layout = this.layout();
        if (!layout) return;
        const step = this.stepOf(event);
        if (!step) return;
        event.preventDefault();
        const at = sectionAt(layout, this.screen().top + 1);
        const next = step.year ? this.yearFrom(layout, at, step.by) : at + step.by;
        const section = layout.sections[Math.max(0, Math.min(layout.sections.length - 1, next))];
        if (section) this.seek(section.top);
    }

    private stepOf(event: KeyboardEvent): { by: number; year: boolean } | null {
        if (pressed(event, TIMELINE_KEYS.newerMonth)) return { by: -1, year: false };
        if (pressed(event, TIMELINE_KEYS.olderMonth)) return { by: 1, year: false };
        if (pressed(event, TIMELINE_KEYS.newerYear)) return { by: -1, year: true };
        if (pressed(event, TIMELINE_KEYS.olderYear)) return { by: 1, year: true };
        return null;
    }

    /** The first section of the year `by` years from the one of section `at` (the next one older, or newer). */
    private yearFrom(layout: TimelineLayout, at: number, by: number): number {
        const year = layout.sections[at]?.year;
        const sections = layout.sections;
        if (by > 0) {
            const next = sections.findIndex((section, index) => index > at && section.year !== year);
            return next < 0 ? sections.length - 1 : next;
        }
        let index = at;
        // The newer year's first month: past the start of this year, then to the start of the year before.
        while (index > 0 && sections[index - 1].year === year) index--;
        if (index === 0) return 0;
        const newer = sections[index - 1].year;
        index--;
        while (index > 0 && sections[index - 1].year === newer) index--;
        return index;
    }

    private layoutOf(counts: Map<string, number>): TimelineLayout | null {
        const buckets = this.buckets();
        const side = cellSide(this.phone(), this.tiles.scale());
        return buckets && this.width() > 0 ? layoutTimeline(buckets, this.width(), side, counts) : null;
    }

    /** The counts of the scope, then the place to go back to (once, for the listing loaded). */
    private async loadBuckets(path: string, q: string): Promise<void> {
        this.counting.abort();
        const counting = (this.counting = new AbortController());
        try {
            const buckets = await this.api.timeline({ path, q }, counting.signal);
            if (counting.signal.aborted) return;
            this.buckets.set(buckets);
            this.failed.set(null);
        } catch (error) {
            if (!counting.signal.aborted) this.failed.set((error as Error).message);
            return;
        }
        const { scrollY } = this.store.timelineRun.restore();
        this.store.timelineRun.restore.set({});
        if (scrollY) requestAnimationFrame(() => window.scrollTo({ top: scrollY, behavior: 'instant' }));
    }

    /** Where the timeline starts on the page, in pixels. */
    private top(): number {
        return this.host.getBoundingClientRect().top + window.scrollY;
    }

    private watchSize(destroyRef: DestroyRef): void {
        const observer = new ResizeObserver(() => {
            // Without the room kept for the scrubber at the right.
            this.width.set(this.host.clientWidth - parseFloat(getComputedStyle(this.host).paddingRight || '0'));
            this.measureScreen();
        });
        observer.observe(this.host);
        const phone = matchMedia(PHONE);
        const onPhone = () => this.phone.set(phone.matches);
        phone.addEventListener('change', onPhone);
        destroyRef.onDestroy(() => {
            observer.disconnect();
            phone.removeEventListener('change', onPhone);
        });
    }

    private watchScroll(destroyRef: DestroyRef): void {
        let frame = 0;
        const onScroll = () => {
            if (!frame) frame = requestAnimationFrame(() => ((frame = 0), this.measureScreen()));
        };
        window.addEventListener('scroll', onScroll, { passive: true });
        window.addEventListener('resize', onScroll, { passive: true });
        destroyRef.onDestroy(() => {
            cancelAnimationFrame(frame);
            window.removeEventListener('scroll', onScroll);
            window.removeEventListener('resize', onScroll);
        });
    }

    /** The screen in the timeline's pixels, in whole cells (nothing to draw anew within a row). */
    private measureScreen(): void {
        const top = window.scrollY - this.top();
        const cell = this.layout()?.cell || 100;
        const screen = { top: Math.floor(top / cell) * cell, bottom: Math.ceil((top + innerHeight) / cell) * cell };
        const current = this.screen();
        if (current.top !== screen.top || current.bottom !== screen.bottom) this.screen.set(screen);
    }

    /**
     * Files changed below the folder shown (here or elsewhere): the counts are read again, and the run loaded again
     * from where it starts, in place.
     */
    private watchChanges(changes: ChangeFeed, destroyRef: DestroyRef): void {
        let timer: ReturnType<typeof setTimeout> | undefined;
        const stop = changes.listen(
            (change) => {
                const path = this.store.route().path;
                if (path && change.path !== path && !change.path.startsWith(`${path}/`)) return;
                clearTimeout(timer);
                timer = setTimeout(() => void this.reload(), 1000);
            },
            { own: true },
        );
        destroyRef.onDestroy(() => {
            stop();
            clearTimeout(timer);
        });
    }

    private async reload(): Promise<void> {
        const { path, q } = this.store.route();
        const layout = this.layout();
        const first = layout?.sections[this.run().first];
        await this.loadBuckets(path, q);
        await this.store.timelineRun.loadFrom(first && this.run().first > 0 ? first.after : null);
    }
}

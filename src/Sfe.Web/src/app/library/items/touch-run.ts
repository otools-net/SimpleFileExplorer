import { DestroyRef } from '@angular/core';
import { fromTouch } from '../../menus/context-menu';
import { BandListing, edgeSpeed } from './rubber-band';

/** The run being made: the item held, whether it ended up selected, the selection then, the finger, the last item. */
interface Run {
    anchor: string;
    selected: boolean;
    base: ReadonlySet<string>;
    finger: number;
    last: string;
    x: number;
    y: number;
    moved: boolean;
}

/**
 * Selecting a run of items with a finger, as phone galleries do: a long press selects (or deselects) the item held
 * (`ContextMenu`, the item's `touch`), and sliding the finger without lifting it then does the same to every item
 * from that one to the one under the finger, in listing order. Sliding back shrinks the run. The page doesn't scroll
 * under the finger meanwhile, except near the top or bottom of the screen, where it scrolls on its own.
 */
export class TouchRun {
    private run: Run | null = null;
    /** The finger last put down: the one a long press belongs to; and the selection then. */
    private finger = -1;
    private selectionAtDown: ReadonlySet<string> | null = null;
    private frame = 0;
    /** The click a browser may send after the lift of a finger that made a run: dropped. */
    private swallowUntil = -Infinity;

    constructor(private readonly listing: BandListing) {}

    /** Listens to the page's touches until `destroyRef` ends. */
    attach(destroyRef: DestroyRef): void {
        const listeners: [string, (event: Event) => void, AddEventListenerOptions][] = [
            ['touchstart', (event) => this.down(event as TouchEvent), { passive: true }],
            ['contextmenu', (event) => this.held(event as MouseEvent), {}],
            ['touchmove', (event) => this.slide(event as TouchEvent), { passive: false }],
            ['touchend', () => this.end(), { passive: true }],
            ['touchcancel', () => this.end(), { passive: true }],
            ['dragstart', (event) => this.noDrag(event), { capture: true }],
            ['click', (event) => this.click(event as MouseEvent), { capture: true }],
        ];
        for (const [type, listener, options] of listeners) document.addEventListener(type, listener, options);
        destroyRef.onDestroy(() => {
            for (const [type, listener, options] of listeners) document.removeEventListener(type, listener, options);
            this.end();
        });
    }

    private down(event: TouchEvent): void {
        if (event.touches.length === 1) {
            this.finger = event.touches[0].identifier;
            this.selectionAtDown = this.listing.selection();
        } else this.end();
    }

    /**
     * A long press the listing took (its item selected or deselected, the event's default prevented): a run starts
     * from that item, with its new state. One that opened a menu instead changed no selection: no run.
     */
    private held(event: MouseEvent): void {
        if (!event.defaultPrevented || !fromTouch(event) || !(event.target instanceof Element)) return;
        if (this.listing.selection() === this.selectionAtDown) return;
        const element = event.target.closest<HTMLElement>('[data-path]');
        const host = this.listing.host();
        if (!element || !host?.contains(element)) return;
        const anchor = element.dataset['path'] ?? '';
        const base = this.listing.selection();
        const [x, y] = [event.clientX, event.clientY];
        this.run = { anchor, selected: base.has(anchor), base, finger: this.finger, last: anchor, x, y, moved: false };
    }

    private slide(event: TouchEvent): void {
        const run = this.run;
        if (!run) return;
        const touch = [...event.touches].find((one) => one.identifier === run.finger) ?? event.touches[0];
        if (!touch || event.touches.length > 1) return this.end();
        if (event.cancelable) event.preventDefault();
        run.x = touch.clientX;
        run.y = touch.clientY;
        this.reach();
        if (!this.frame && edgeSpeed(run.y)) this.frame = requestAnimationFrame(() => this.scroll());
    }

    /**
     * The item under the finger, even under the selection bar or the sticky location bar (the screen's edges, where
     * the page scrolls): the run goes from the item held to it.
     */
    private reach(): void {
        const run = this.run;
        const host = this.listing.host();
        if (!run || !host) return;
        const element = document
            .elementsFromPoint(run.x, run.y)
            .map((under) => under.closest<HTMLElement>('[data-path]'))
            .find((under) => under && host.contains(under));
        const path = element?.dataset['path'];
        if (!path || path === run.last) return;
        const shown = this.listing.picked.shown().map((item) => item.path);
        const from = shown.indexOf(run.anchor);
        const to = shown.indexOf(path);
        if (from < 0 || to < 0) return;
        run.last = path;
        run.moved = true;
        const paths = shown.slice(Math.min(from, to), Math.max(from, to) + 1);
        this.listing.picked.paint(run.base, paths, run.selected);
    }

    /** Near the top or bottom of the screen, the page scrolls on its own while the finger stays. */
    private scroll(): void {
        this.frame = 0;
        const speed = this.run ? edgeSpeed(this.run.y) : 0;
        if (!speed) return;
        scrollBy(0, speed);
        this.reach();
        this.frame = requestAnimationFrame(() => this.scroll());
    }

    /** A link held then slid would start dragging it (Android): the run takes the finger instead. */
    private noDrag(event: Event): void {
        if (this.run) event.preventDefault();
    }

    private click(event: MouseEvent): void {
        if (performance.now() > this.swallowUntil) return;
        this.swallowUntil = -Infinity;
        event.preventDefault();
        event.stopPropagation();
    }

    private end(): void {
        if (this.run?.moved) this.swallowUntil = performance.now() + 600;
        this.run = null;
        cancelAnimationFrame(this.frame);
        this.frame = 0;
    }
}

import { DestroyRef } from '@angular/core';
import { LibraryItem } from '../../core/models/models';
import { ListingSelection } from '../listing-selection';

/** How far the mouse moves before a press on empty space draws a rectangle: a click stays a click. */
const START_PX = 5;
/** The strip along the top and bottom of the window where drawing scrolls the page, and the speed at its very edge. */
const EDGE_PX = 56;
const SPEED_PX = 28;
/**
 * Where a press starts a rectangle: the empty space of the listing, between and around its items. Not an item (its
 * links are dragged to move files), a text (it may be selected), nor a control.
 */
const EMPTY_SPACE = 'main.page, sfe-listing, sfe-listing .content, sfe-listing .files, sfe-listing .folders';

/** A point or a box in the page's own pixels (from its top-left corner, whatever the scroll). */
interface Point {
    x: number;
    y: number;
}
interface Box {
    path: string;
    left: number;
    top: number;
    right: number;
    bottom: number;
}

/** What the rectangle selects in: the listing's selection, its items (a new array once a page is added), its host. */
export interface BandListing {
    readonly picked: ListingSelection;
    selection(): ReadonlySet<string>;
    items(): LibraryItem[];
    host(): HTMLElement | null;
}

/**
 * Rectangle ("rubber band") selection with the mouse, as desktop file managers do: a press on the listing's empty
 * space then a drag draws a rectangle, and the items it touches are selected. With Ctrl, ⌘ or Shift they are added
 * to the selection; without, they replace it. Near the top or bottom of the window the page scrolls, and the
 * rectangle grows with it; new pages loaded meanwhile join in. Esc puts the selection back as it was.
 */
export class RubberBand {
    private start: Point | null = null;
    private pointer: Point = { x: 0, y: 0 };
    private drawing = false;
    private before: ReadonlySet<string> = new Set();
    private base: ReadonlySet<string> = new Set();
    private hits = new Set<string>();
    private boxes: Box[] = [];
    private boxesOf: LibraryItem[] | null = null;
    private band: HTMLElement | null = null;
    private frame = 0;
    /** The click the browser sends after a drawn rectangle's release: dropped. */
    private swallowClick = false;

    constructor(private readonly listing: BandListing) {}

    /** Listens to the page's mouse until `destroyRef` ends. */
    attach(destroyRef: DestroyRef): void {
        const listeners: [EventTarget, string, (event: Event) => void, boolean][] = [
            [document, 'pointerdown', (event) => this.press(event as PointerEvent), false],
            [document, 'mousedown', (event) => this.holdText(event as MouseEvent), false],
            [window, 'mousemove', (event) => this.move(event as MouseEvent), false],
            [window, 'mouseup', () => this.release(), false],
            [window, 'blur', () => this.release(), false],
            [document, 'keydown', (event) => this.escape(event as KeyboardEvent), true],
            [document, 'click', (event) => this.click(event as MouseEvent), true],
        ];
        for (const [target, type, listener, capture] of listeners) target.addEventListener(type, listener, capture);
        destroyRef.onDestroy(() => {
            for (const [target, type, listener, capture] of listeners)
                target.removeEventListener(type, listener, capture);
            this.end();
        });
    }

    /** A press of the mouse's main button on the listing's empty space: a rectangle may start. */
    private press(event: PointerEvent): void {
        this.end();
        const target = event.target instanceof Element ? event.target : null;
        if (event.pointerType !== 'mouse' || event.button !== 0 || !target?.matches(EMPTY_SPACE)) return;
        if (!this.listing.host()?.isConnected) return;
        this.start = { x: event.clientX + scrollX, y: event.clientY + scrollY };
        this.pointer = { x: event.clientX, y: event.clientY };
        this.before = this.listing.selection();
        this.base = event.ctrlKey || event.metaKey || event.shiftKey ? this.before : new Set();
    }

    /** The press that may start a rectangle selects no text and leaves the focus where it is. */
    private holdText(event: MouseEvent): void {
        if (this.start) event.preventDefault();
    }

    private move(event: MouseEvent): void {
        if (!this.start) return;
        if (!(event.buttons & 1)) return this.release();
        this.pointer = { x: event.clientX, y: event.clientY };
        if (!this.drawing) {
            const moved = Math.hypot(this.pointer.x + scrollX - this.start.x, this.pointer.y + scrollY - this.start.y);
            if (moved < START_PX) return;
            this.drawing = true;
            this.hits = new Set();
            this.band = document.body.appendChild(document.createElement('div'));
            this.band.className = 'rubber-band';
            document.documentElement.classList.add('rubber-banding');
        }
        this.schedule();
    }

    private schedule(): void {
        if (!this.frame) this.frame = requestAnimationFrame(() => this.draw());
    }

    /** One frame: the page scrolled near an edge, the rectangle drawn, the items it touches selected. */
    private draw(): void {
        this.frame = 0;
        const start = this.start;
        if (!start || !this.drawing || !this.band) return;
        const speed = edgeSpeed(this.pointer.y);
        if (speed) scrollBy(0, speed);
        const end = { x: this.pointer.x + scrollX, y: this.pointer.y + scrollY };
        const rect = {
            left: Math.min(start.x, end.x),
            top: Math.min(start.y, end.y),
            right: Math.max(start.x, end.x),
            bottom: Math.max(start.y, end.y),
        };
        Object.assign(this.band.style, {
            left: `${rect.left - scrollX}px`,
            top: `${rect.top - scrollY}px`,
            width: `${rect.right - rect.left}px`,
            height: `${rect.bottom - rect.top}px`,
        });
        this.select(rect);
        if (speed) this.schedule();
    }

    /** Selects the items the rectangle touches (when they changed): the selection before, plus them. */
    private select(rect: Omit<Box, 'path'>): void {
        const hits = new Set(
            this.itemBoxes()
                .filter((box) => box.left < rect.right && box.right > rect.left)
                .filter((box) => box.top < rect.bottom && box.bottom > rect.top)
                .map((box) => box.path),
        );
        if (hits.size === this.hits.size && [...hits].every((path) => this.hits.has(path))) return;
        this.hits = hits;
        this.listing.picked.paint(this.base, hits, true);
    }

    /** Where the listed items are in the page: measured once, and again once the listing changed (a page added). */
    private itemBoxes(): Box[] {
        const items = this.listing.items();
        if (this.boxesOf === items) return this.boxes;
        this.boxesOf = items;
        const elements = this.listing.host()?.querySelectorAll<HTMLElement>('[data-path]') ?? [];
        this.boxes = [...elements].map((element) => {
            const box = element.getBoundingClientRect();
            return {
                path: element.dataset['path'] ?? '',
                left: box.left + scrollX,
                top: box.top + scrollY,
                right: box.right + scrollX,
                bottom: box.bottom + scrollY,
            };
        });
        return this.boxes;
    }

    private release(): void {
        if (this.drawing) {
            this.swallowClick = true;
            setTimeout(() => (this.swallowClick = false));
        }
        this.end();
    }

    /** Esc while drawing: the rectangle goes, the selection is what it was. */
    private escape(event: KeyboardEvent): void {
        if (event.key !== 'Escape' || !this.drawing) return;
        event.preventDefault();
        event.stopPropagation();
        this.listing.picked.paint(this.before, [], true);
        this.end();
    }

    private click(event: MouseEvent): void {
        if (!this.swallowClick) return;
        this.swallowClick = false;
        event.preventDefault();
        event.stopPropagation();
    }

    private end(): void {
        cancelAnimationFrame(this.frame);
        this.frame = 0;
        this.start = null;
        this.drawing = false;
        this.boxes = [];
        this.boxesOf = null;
        this.band?.remove();
        this.band = null;
        document.documentElement.classList.remove('rubber-banding');
    }
}

/** How fast the page scrolls with the pointer at `y`: up near the top (under the sticky bars), down near the bottom. */
export function edgeSpeed(y: number): number {
    const top = document.querySelector('.topbar')?.getBoundingClientRect().bottom ?? 0;
    if (y < top + EDGE_PX) return -Math.round(SPEED_PX * Math.min(1, (top + EDGE_PX - y) / EDGE_PX));
    const bottom = innerHeight;
    if (y > bottom - EDGE_PX) return Math.round(SPEED_PX * Math.min(1, (y - (bottom - EDGE_PX)) / EDGE_PX));
    return 0;
}

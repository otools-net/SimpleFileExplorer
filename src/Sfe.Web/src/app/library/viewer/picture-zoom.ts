import { computed, signal } from '@angular/core';
import { clampAxis } from './clamp-axis';

/** A press on the picture that moves less than this (CSS pixels) is a click (zoom), not a drag. */
const CLICK_SLOP = 4;
/** Two fingers can make a picture this many times larger than it fits the screen, or its actual size if larger. */
const PINCH_MAX_FIT = 3;
/** Pinched back to within this much of the size that fits the screen: fitted again. */
const PINCH_FIT_SLACK = 1.05;

/** A size on the screen, in CSS pixels. */
export interface Size {
    width: number;
    height: number;
}

/** What @use-gesture's pinch tells: its first and last moves, the spread, the point between the fingers. */
export interface PinchState {
    first: boolean;
    last: boolean;
    movement: [number, number];
    origin: [number, number];
    /** The size the pinch started from (what the previous move returned). */
    memo?: Size;
}

/**
 * What the zoom needs from the viewer: the picture shown, the stage, and whether a picture that may zoom is shown (not
 * during a slideshow).
 */
export interface PictureZoomHost {
    picture(): HTMLImageElement | undefined;
    stage(): HTMLElement;
    showsPicture(): boolean;
}

/**
 * A picture shown smaller than it is, seen at its actual size (a click, Z) or at the size two fingers make, and
 * dragged or scrolled around within its edges. Made by `ViewerComponent`.
 */
export class PictureZoom {
    /** The original is shown smaller than it is (fitted to the stage): clicking it shows it at its actual size. */
    readonly zoomable = signal(false);
    /**
     * The picture larger than it fits: at its actual size (a click, Z: one picture pixel per CSS pixel, as a browser
     * shows a picture at 100%), or at the size two fingers made (`pinch`).
     */
    readonly zoomed = signal(false);
    /** The zoomed picture's size on the screen. */
    readonly actualSize = signal<Size>({ width: 0, height: 0 });
    /** The zoomed picture's top-left corner, relative to the stage. */
    private readonly pan = signal({ x: 0, y: 0 });
    readonly dragging = signal(false);
    /** The picture's size fitted to the stage, measured before it zooms: the smallest a pinch makes it. */
    private fitSize: Size = { width: 0, height: 0 };
    private drag: {
        pointerId: number;
        startX: number;
        startY: number;
        panX: number;
        panY: number;
        moved: boolean;
    } | null = null;

    /** The picture's CSS transform: moved by `pan` while zoomed. */
    readonly transform = computed(() => {
        const pan = this.pan();
        return this.zoomed() ? `translate(${pan.x}px, ${pan.y}px)` : null;
    });

    constructor(private readonly host: PictureZoomHost) {}

    /** Another file shown, or none: fitted, nothing to zoom yet. */
    reset(): void {
        this.zoomed.set(false);
        this.zoomable.set(false);
        this.endDrag();
    }

    /** Once the original is drawn, and when the window changes size: is it shown smaller than it is? */
    measure(): void {
        const picture = this.host.picture();
        if (!picture || this.zoomed()) return;
        const box = picture.getBoundingClientRect();
        this.fitSize = { width: box.width, height: box.height };
        this.zoomable.set(picture.naturalWidth > box.width + 1 || picture.naturalHeight > box.height + 1);
    }

    /** The window changed size: the zoomed picture stays inside its edges, a fitted one is measured again. */
    resize(): void {
        if (this.zoomed()) this.pan.update((pan) => this.clampPan(pan.x, pan.y));
        else this.measure();
    }

    /** Shows the picture at its actual size, keeping the point clicked (else the centre) where it is on the screen. */
    zoomIn(clientX?: number, clientY?: number): void {
        const picture = this.host.picture();
        if (!picture || this.zoomed() || !this.zoomable()) return;
        this.zoomTo(picture, picture.naturalWidth, picture.naturalHeight, clientX, clientY);
    }

    zoomOut(): void {
        this.zoomed.set(false);
        this.endDrag();
    }

    /** Z: the actual size, or back to fitting the screen. */
    toggle(): void {
        if (this.zoomed()) this.zoomOut();
        else this.zoomIn();
    }

    /**
     * Two fingers on a picture: it follows their spread, around the point between them, from the size that fits the
     * screen up to `PINCH_MAX_FIT` times it (or its actual size, if larger); let go near the fitted size, it fits
     * again. A finger moving it once zoomed is the drag of `pointerMove`.
     */
    pinch({ first, last, movement: [scale], origin: [x, y], memo }: PinchState): Size | undefined {
        const picture = this.host.picture();
        if (!picture || !this.host.showsPicture()) return undefined;
        if (first || !memo) {
            // Not a drag nor a tap any more (nor a swipe: `onTouchStart` sees the two fingers).
            this.endDrag();
            if (!this.zoomed()) this.measure();
            memo = this.zoomed() ? this.actualSize() : { ...this.fitSize };
        }
        const fit = this.fitSize;
        if (!fit.width || !fit.height) return memo;
        const largest = Math.max(picture.naturalWidth, fit.width * PINCH_MAX_FIT);
        const width = Math.min(largest, Math.max(fit.width, memo.width * scale));
        const height = (width * fit.height) / fit.width;
        if (last && width <= fit.width * PINCH_FIT_SLACK) this.zoomOut();
        else if (width > fit.width + 0.5 || this.zoomed()) this.zoomTo(picture, width, height, x, y);
        return memo;
    }

    /** Moves the zoomed picture by `dx`, `dy` (the wheel scrolling it), within its edges. */
    scrollBy(dx: number, dy: number): void {
        this.pan.update((pan) => this.clampPan(pan.x - dx, pan.y - dy));
    }

    pointerDown(event: PointerEvent): void {
        if (event.button !== 0 || !this.host.showsPicture() || !(this.zoomed() || this.zoomable())) return;
        const pan = this.pan();
        this.drag = {
            pointerId: event.pointerId,
            startX: event.clientX,
            startY: event.clientY,
            panX: pan.x,
            panY: pan.y,
            moved: false,
        };
        if (this.zoomed()) {
            // Keeps the moves coming when the pointer leaves the picture, and stops the browser selecting it.
            (event.target as Element).setPointerCapture?.(event.pointerId);
            event.preventDefault();
        }
    }

    pointerMove(event: PointerEvent): void {
        const drag = this.drag;
        if (!drag || event.pointerId !== drag.pointerId) return;
        const dx = event.clientX - drag.startX;
        const dy = event.clientY - drag.startY;
        if (!drag.moved && Math.abs(dx) <= CLICK_SLOP && Math.abs(dy) <= CLICK_SLOP) return;
        drag.moved = true;
        if (this.zoomed()) {
            this.dragging.set(true);
            this.pan.set(this.clampPan(drag.panX + dx, drag.panY + dy));
        }
    }

    /** A press that didn't move is a click: actual size, or back to fitting the screen. */
    pointerUp(event: PointerEvent): void {
        const drag = this.drag;
        if (!drag || event.pointerId !== drag.pointerId) return;
        this.endDrag();
        if (drag.moved) return;
        if (this.zoomed()) this.zoomOut();
        else this.zoomIn(event.clientX, event.clientY);
    }

    endDrag(): void {
        this.drag = null;
        this.dragging.set(false);
    }

    /**
     * Shows the picture `width` × `height`, keeping the point at `clientX`, `clientY` (else the centre) where it is.
     */
    private zoomTo(picture: HTMLImageElement, width: number, height: number, clientX?: number, clientY?: number): void {
        const box = picture.getBoundingClientRect();
        const stage = this.host.stage().getBoundingClientRect();
        const x = clientX ?? box.left + box.width / 2;
        const y = clientY ?? box.top + box.height / 2;
        this.actualSize.set({ width, height });
        this.zoomed.set(true);
        this.pan.set(
            this.clampPan(
                x - stage.left - (box.width ? (x - box.left) / box.width : 0.5) * width,
                y - stage.top - (box.height ? (y - box.top) / box.height : 0.5) * height,
            ),
        );
    }

    private clampPan(x: number, y: number): { x: number; y: number } {
        const stage = this.host.stage().getBoundingClientRect();
        const { width, height } = this.actualSize();
        return { x: clampAxis(x, stage.width, width), y: clampAxis(y, stage.height, height) };
    }
}

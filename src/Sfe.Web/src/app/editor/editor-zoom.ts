import { computed, signal } from '@angular/core';
import { PinchGesture } from '@use-gesture/vanilla';
import { Size } from './edits';

/** The zoom levels that − and + step through. */
const LEVELS = [0.05, 0.1, 0.25, 0.33, 0.5, 0.67, 1, 1.5, 2, 3, 4, 6, 8];
const MIN = LEVELS[0];
const MAX = LEVELS[LEVELS.length - 1];
/** The room left around the picture when it fits the stage, in pixels (the stage's padding). */
const ROOM = 32;

/** What the zoom reads of the editor. */
export interface EditorZoomHost {
    /** The stage, which scrolls a picture larger than it. */
    stage(): HTMLElement | undefined;
    /** The size of the picture with the edits applied, in pixels. */
    size(): Size;
}

/** What @use-gesture's pinch tells: its first move, the spread since then, the point between the fingers. */
export interface EditorPinch {
    first: boolean;
    movement: [number, number];
    origin: [number, number];
    memo?: number;
}

/**
 * The zoom of the picture on the editor's stage: it fits the stage at first (never larger than its actual size), and
 * −, +, Ctrl + wheel, two fingers or 0 (fit) change it. A picture larger than the stage scrolls in it; the point under
 * the pointer (or between the fingers) stays where it is. The tools measure the picture's box on the screen, so they
 * work at any zoom.
 */
export class EditorZoom {
    /** The zoom chosen; null: the picture fits the stage. */
    readonly level = signal<number | null>(null);
    /** The zoom at which the picture fits the stage (at most 1), measured. */
    private readonly fitLevel = signal(1);

    /** The zoom shown. */
    readonly shown = computed(() => this.level() ?? this.fitLevel());
    readonly percent = computed(() => Math.round(this.shown() * 100));
    readonly fitted = computed(() => this.level() === null);
    /** The picture's size on the screen when zoomed; null when it fits (CSS keeps it within the stage then). */
    readonly box = computed((): Size | null => {
        const level = this.level();
        const size = this.host.size();
        return level === null ? null : { width: size.width * level, height: size.height * level };
    });

    constructor(private readonly host: EditorZoomHost) {}

    /** The stage or the picture changed size: the zoom that fits is measured again. */
    measure(): void {
        const stage = this.host.stage();
        const size = this.host.size();
        // A stage with no size (hidden, or not laid out yet) says nothing of what fits.
        if (!stage?.clientWidth || !stage.clientHeight || !size.width || !size.height) return;
        const width = Math.max(1, stage.clientWidth - ROOM);
        const height = Math.max(1, stage.clientHeight - ROOM);
        this.fitLevel.set(Math.min(1, width / size.width, height / size.height));
    }

    fit(): void {
        this.level.set(null);
    }

    zoomIn(at?: { clientX: number; clientY: number }): void {
        const current = this.shown();
        this.zoomTo(LEVELS.find((level) => level > current + 0.001) ?? MAX, at);
    }

    zoomOut(at?: { clientX: number; clientY: number }): void {
        const current = this.shown();
        const lower = [...LEVELS].reverse().find((level) => level < current - 0.001) ?? MIN;
        // Down to the size that fits: fitted again.
        if (lower <= this.fitLevel()) this.fit();
        else this.zoomTo(lower, at);
    }

    /** Ctrl + wheel (and a touchpad's pinch): zooms around the pointer. False when the wheel isn't for the zoom. */
    wheel(event: WheelEvent): boolean {
        if (!event.ctrlKey && !event.metaKey) return false;
        event.preventDefault();
        if (event.deltaY < 0) this.zoomIn(event);
        else if (event.deltaY > 0) this.zoomOut(event);
        return true;
    }

    /** Two fingers on `stage` zoom while `active` (@use-gesture, as the viewer); returns what stops it. */
    followPinch(stage: HTMLElement, active: () => boolean): () => void {
        const pinch = new PinchGesture(stage, (state) => (active() ? this.pinch(state as EditorPinch) : undefined), {
            pinchOnWheel: false,
        });
        return () => pinch.destroy();
    }

    /** Two fingers: the zoom follows their spread, around the point between them. Returns the zoom it started from. */
    pinch({ first, movement: [scale], origin: [clientX, clientY], memo }: EditorPinch): number {
        const start = first || memo === undefined ? this.shown() : memo;
        const level = Math.min(MAX, Math.max(Math.min(MIN, this.fitLevel()), start * scale));
        if (level <= this.fitLevel() + 0.001) this.fit();
        else this.zoomTo(level, { clientX, clientY });
        return start;
    }

    /** Zooms to `level`, the point `at` of the screen (else the stage's centre) staying where it is. */
    private zoomTo(level: number, at?: { clientX: number; clientY: number }): void {
        const stage = this.host.stage();
        const before = this.shown();
        const clamped = Math.min(MAX, Math.max(MIN, level));
        if (!stage) {
            this.level.set(clamped);
            return;
        }
        const box = stage.getBoundingClientRect();
        const x = (at?.clientX ?? box.left + box.width / 2) - box.left;
        const y = (at?.clientY ?? box.top + box.height / 2) - box.top;
        // The picture's point under (x, y), in its pixels, before the change.
        const pictureX = (stage.scrollLeft + x) / before;
        const pictureY = (stage.scrollTop + y) / before;
        this.level.set(clamped);
        // Once drawn at the new size, the stage scrolls so that the same point is under (x, y) again.
        requestAnimationFrame(() => {
            stage.scrollLeft = pictureX * clamped - x;
            stage.scrollTop = pictureY * clamped - y;
        });
    }
}

// Mouse wheel (not over a view that scrolls itself, such as text): down = next, up = previous. A touchpad sends a long
// burst of small deltas (with inertia), so they add up to a step and the rest of the gesture is ignored until it
// pauses, otherwise one flick would skip several files. Wheel notches are large: they only wait a short fixed time, so
// each one still moves.
const WHEEL_STEP = 50;
const WHEEL_PAUSE_MS = 250;

/** Where keys, the wheel and swipes belong to what is shown (a text view's own scrolling, cursor and shortcuts). */
export const OWNS_KEYS = '[data-owns-keys]';

/** The wheel's turns as steps through the files: -1 (previous), 1 (next), or 0 (not a step yet, or ignored). */
export class WheelSteps {
    private delta = 0;
    private blockedUntil = 0;

    /** The step of this wheel event, received at `now` (ms, `performance.now()`). */
    step(event: WheelEvent, now: number): -1 | 0 | 1 {
        const raw = Math.abs(event.deltaY) >= Math.abs(event.deltaX) ? event.deltaY : event.deltaX;
        // deltaMode 1 = lines, 2 = pages: count each as a full step.
        const delta = event.deltaMode === 0 ? raw : Math.sign(raw) * WHEEL_STEP;
        if (now < this.blockedUntil) {
            if (Math.abs(delta) < WHEEL_STEP) this.blockedUntil = now + WHEEL_PAUSE_MS;
            return 0;
        }
        this.delta += delta;
        if (Math.abs(this.delta) < WHEEL_STEP) return 0;
        const step = this.delta > 0 ? 1 : -1;
        this.delta = 0;
        this.blockedUntil = now + WHEEL_PAUSE_MS;
        return step;
    }
}

/** How far the wheel scrolls a picture shown at its actual size, as a page would (Shift: sideways), in pixels. */
export function wheelScroll(event: WheelEvent): { dx: number; dy: number } {
    const lines = event.deltaMode === 0 ? 1 : WHEEL_STEP;
    const dx = (event.shiftKey ? event.deltaY : event.deltaX) * lines;
    const dy = (event.shiftKey ? 0 : event.deltaY) * lines;
    return { dx, dy };
}

/** A point on the screen, as touches and pointer events give it. */
export interface ScreenPoint {
    clientX: number;
    clientY: number;
}

/** A finger moved from `start` to `end`: a swipe to the next file (1), the previous one (-1), or none (0). */
export function swipeStep(start: ScreenPoint, end: ScreenPoint): -1 | 0 | 1 {
    const dx = end.clientX - start.clientX;
    const dy = end.clientY - start.clientY;
    if (Math.abs(dx) > 60 && Math.abs(dx) > Math.abs(dy) * 1.5) return dx < 0 ? 1 : -1;
    return 0;
}

/** What the stage's swipes and wheel do in the viewer (`ViewerComponent`). */
export interface StageGesturesHost {
    /** Shows the previous (-1) or the next (1) file. */
    go(step: -1 | 1): void;
    /** A picture is shown at its actual size: the wheel scrolls it, a finger drags it. */
    zoomed(): boolean;
    scrollBy(dx: number, dy: number): void;
}

/**
 * Swipes left and right on touch screens, and the wheel, on the viewer's stage: the previous or next file; the wheel
 * scrolls a picture shown at its actual size instead. Not over the player's controls (the seek bar) nor in a view
 * that owns its keys and scrolling (a text).
 */
export class StageGestures {
    private touchStart: Touch | null = null;
    private readonly wheelSteps = new WheelSteps();

    constructor(private readonly host: StageGesturesHost) {}

    touchstart(event: TouchEvent): void {
        // Dragging the video seek bar is not a swipe, nor is moving a picture shown at its actual size.
        const onControls = (event.target as Element).closest?.(`.player-controls, ${OWNS_KEYS}`);
        this.touchStart = event.touches.length === 1 && !onControls && !this.host.zoomed() ? event.touches[0] : null;
    }

    touchend(event: TouchEvent): void {
        if (!this.touchStart) return;
        const step = swipeStep(this.touchStart, event.changedTouches[0]);
        this.touchStart = null;
        if (step) this.host.go(step);
    }

    wheel(event: WheelEvent): void {
        // Ctrl+wheel is the browser zoom; the player's controls (seek bar) keep the wheel to themselves.
        if (event.ctrlKey || (event.target as Element).closest?.(`.player-controls, ${OWNS_KEYS}`)) return;
        event.preventDefault();
        if (this.host.zoomed()) {
            // A picture at its actual size scrolls instead, as a page would (Shift: sideways).
            const { dx, dy } = wheelScroll(event);
            this.host.scrollBy(dx, dy);
            return;
        }
        const step = this.wheelSteps.step(event, performance.now());
        if (step) this.host.go(step);
    }
}

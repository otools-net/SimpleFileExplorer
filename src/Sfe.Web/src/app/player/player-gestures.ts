import { signal } from '@angular/core';

const DOUBLE_TAP_MS = 300; // max delay between the two taps of a double tap
const HOLD_FAST_MS = 1500; // holding a finger on the right third this long plays at FAST_RATE until it lifts
/** The rate a held finger plays the video at. */
export const FAST_RATE = 2;
const HOLD_SLOP_PX = 20; // a finger moving further than this is not holding

/** What the touch gestures on the picture ask the player. */
export interface PlayerGesturesHost {
    video(): HTMLVideoElement;
    /** The rate of the speed button (back to it when a hold ends). */
    speed(): number;
    /** A run of seek taps on this side (-1, 1) is going on at `now`. */
    inStreak(direction: number, now: number): boolean;
    stepSeek(direction: number, now: number): void;
    togglePlay(): void;
    toggleControls(): void;
    showControls(): void;
    toggleFullscreen(): void;
}

/**
 * Touch on the picture: double-tap the left/right third to jump back/forward (keep tapping to jump further),
 * double-tap the middle to play/pause, single tap to show/hide the controls, hold the right third to play at
 * FAST_RATE until the finger lifts. The mouse: a click plays or pauses, a double click toggles fullscreen.
 */
export class PlayerGestures {
    /** While a held finger plays the video at FAST_RATE. */
    readonly fast = signal(false);
    /** The pointer of the last press: taps also produce clicks, which only the mouse's act on. */
    pointerType = 'mouse';

    private singleTapTimer = 0;
    private holdTimer = 0;
    private holdStart = { x: 0, y: 0 };
    private lastTap = { time: 0, x: 0 };

    constructor(private readonly host: PlayerGesturesHost) {}

    /** Touch handles single and double taps itself; the mouse uses click and dblclick. */
    tap(event: PointerEvent): void {
        if (event.pointerType === 'mouse') return;
        if (this.endHold()) return; // lifting the finger after a hold is not a tap

        const rect = (event.currentTarget as HTMLElement).getBoundingClientRect();
        const x = event.clientX - rect.left;
        const direction = tapSide(x, rect.width);
        const now = performance.now();

        // Already in a run of seek taps on this side: every tap jumps again.
        if (direction && this.host.inStreak(direction, now)) {
            clearTimeout(this.singleTapTimer);
            this.host.stepSeek(direction, now);
            return;
        }

        if (now - this.lastTap.time < DOUBLE_TAP_MS && Math.abs(x - this.lastTap.x) < 80) {
            clearTimeout(this.singleTapTimer);
            this.lastTap = { time: 0, x: 0 };
            if (direction) this.host.stepSeek(direction, now);
            else this.host.togglePlay();
            return;
        }

        this.lastTap = { time: now, x };
        clearTimeout(this.singleTapTimer);
        this.singleTapTimer = setTimeout(() => this.host.toggleControls(), DOUBLE_TAP_MS);
    }

    /** A finger held on the right third of a playing video plays it at FAST_RATE once HOLD_FAST_MS have passed. */
    pointerDown(event: PointerEvent): void {
        this.pointerType = event.pointerType;
        this.endHold();
        if (event.pointerType === 'mouse') return;
        const rect = (event.currentTarget as HTMLElement).getBoundingClientRect();
        if (event.clientX - rect.left <= rect.width * 0.65) return;
        this.holdStart = { x: event.clientX, y: event.clientY };
        this.holdTimer = setTimeout(() => {
            const video = this.host.video();
            if (video.paused || video.ended) return;
            clearTimeout(this.singleTapTimer);
            video.playbackRate = FAST_RATE;
            this.fast.set(true);
        }, HOLD_FAST_MS);
    }

    /** A finger that moves is not holding. */
    pointerMove(event: PointerEvent): void {
        if (
            this.holdTimer &&
            !this.fast() &&
            Math.hypot(event.clientX - this.holdStart.x, event.clientY - this.holdStart.y) > HOLD_SLOP_PX
        ) {
            clearTimeout(this.holdTimer);
            this.holdTimer = 0;
        }
    }

    /** Stops waiting for a hold, or ends one: back to the rate of the speed button. Returns whether one was on. */
    endHold(): boolean {
        clearTimeout(this.holdTimer);
        this.holdTimer = 0;
        if (!this.fast()) return false;
        this.fast.set(false);
        this.host.video().playbackRate = this.host.speed();
        return true;
    }

    /** Phones open a menu on a long press, which would interrupt the hold. */
    contextMenu(event: Event): void {
        if (this.pointerType !== 'mouse') event.preventDefault();
    }

    // Taps also produce click/dblclick events, and older Safari doesn't say they came from a touch: the pointer type
    // is remembered from pointerdown instead.
    click(): void {
        if (this.pointerType !== 'mouse') return;
        this.host.togglePlay();
        this.host.showControls();
    }

    doubleClick(): void {
        if (this.pointerType === 'mouse') this.host.toggleFullscreen();
    }

    /** The player goes: no tap or hold is waited for. */
    destroy(): void {
        clearTimeout(this.singleTapTimer);
        clearTimeout(this.holdTimer);
    }
}

/** The side of the picture a tap at `x` falls on: the left third (-1), the right third (1) or the middle (0). */
function tapSide(x: number, width: number): -1 | 0 | 1 {
    if (x < width * 0.35) return -1;
    return x > width * 0.65 ? 1 : 0;
}

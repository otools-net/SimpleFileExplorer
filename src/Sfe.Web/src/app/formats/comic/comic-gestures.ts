import { ComicTurn, swipeTurn, tapTurn, turnOf } from './comic-layout';

/** What the gestures ask of the reader. */
export interface ComicGestureHost {
    rightToLeft(): boolean;
    /** All the pages one under the other: the stage scrolls, taps and swipes turn nothing. */
    scrolling(): boolean;
    stage(): HTMLElement | undefined;
    /** The view before (-1) or after (1). */
    turn(step: -1 | 1): void;
    /** The first page or the last. */
    edge(last: boolean): void;
}

/** Time between two turns by the wheel: a flick of the wheel turns one page, not ten. */
const WHEEL_TURN_MS = 350;

/**
 * Keys, taps, swipes and the wheel of the comic reader (comic-reader.md): ← and → turn towards their side (the next
 * page is on the left when read right to left), Space and Page Down scroll the page down then turn it, Home and End go
 * to the first and last pages; a tap on the left or right third of the stage turns towards that side, a swipe sideways
 * too; the wheel turns the page once the page can't scroll further that way.
 */
export class ComicGestures {
    private touch: { x: number; y: number } | null = null;
    private swiped = false;
    private wheelTurned = 0;

    constructor(private readonly host: ComicGestureHost) {}

    keydown(event: KeyboardEvent): void {
        if (event.defaultPrevented || event.ctrlKey || event.metaKey || event.altKey) return;
        const target = event.target as Element | null;
        if (target?.closest?.('input, select, textarea')) return;
        // Space presses a focused button.
        if (event.key === ' ' && target?.closest?.('button, a')) return;
        const step = this.keyTurn(event);
        if (step === null) return;
        event.preventDefault();
        if (step === 'first' || step === 'last') this.host.edge(step === 'last');
        else if (step !== 0) this.host.turn(step);
    }

    touchstart(event: TouchEvent): void {
        const touch = event.touches.length === 1 ? event.touches[0] : null;
        this.touch = touch ? { x: touch.clientX, y: touch.clientY } : null;
    }

    touchend(event: TouchEvent): void {
        const start = this.touch;
        const touch = event.changedTouches[0];
        this.touch = null;
        if (!start || !touch || this.host.scrolling() || this.scrollsSideways()) return;
        const step = swipeTurn(touch.clientX - start.x, touch.clientY - start.y, this.host.rightToLeft());
        if (step === 0) return;
        // The click that follows a touch is not a tap any more.
        this.swiped = true;
        this.host.turn(step);
    }

    click(event: MouseEvent): void {
        const swiped = this.swiped;
        this.swiped = false;
        const stage = this.host.stage();
        if (swiped || !stage || this.host.scrolling() || event.button !== 0) return;
        const box = stage.getBoundingClientRect();
        const step = tapTurn(event.clientX - box.left, box.width, this.host.rightToLeft());
        if (step !== 0) this.host.turn(step);
    }

    wheel(event: WheelEvent): void {
        const stage = this.host.stage();
        if (!stage || this.host.scrolling() || event.ctrlKey || event.deltaY === 0) return;
        const down = event.deltaY > 0;
        const room = down ? stage.scrollHeight - stage.clientHeight - stage.scrollTop : stage.scrollTop;
        if (room > 1) return;
        event.preventDefault();
        if (event.timeStamp - this.wheelTurned < WHEEL_TURN_MS) return;
        this.wheelTurned = event.timeStamp;
        this.host.turn(down ? 1 : -1);
    }

    /** The turn a key asks for; null for a key the reader leaves alone. */
    private keyTurn(event: KeyboardEvent): ComicTurn | 'first' | 'last' | null {
        const rightToLeft = this.host.rightToLeft();
        switch (event.key) {
            case 'ArrowLeft':
                return turnOf('left', rightToLeft);
            case 'ArrowRight':
                return turnOf('right', rightToLeft);
            case 'Home':
                return 'first';
            case 'End':
                return 'last';
            case 'PageDown':
            case ' ':
                return this.pageKey(event.key === ' ' && event.shiftKey ? -1 : 1);
            case 'PageUp':
                return this.pageKey(-1);
            default:
                return null;
        }
    }

    /** Space and Page Up / Down: the page scrolls while it can (null: the browser scrolls it), then turns. */
    private pageKey(step: -1 | 1): ComicTurn | null {
        const stage = this.host.stage();
        if (!stage || this.host.scrolling()) return null;
        const room = step > 0 ? stage.scrollHeight - stage.clientHeight - stage.scrollTop : stage.scrollTop;
        return room > 1 ? null : step;
    }

    /** A page wider than the stage (original size) scrolls sideways under the finger: no swipe then. */
    private scrollsSideways(): boolean {
        const stage = this.host.stage();
        return !!stage && stage.scrollWidth > stage.clientWidth + 1;
    }
}

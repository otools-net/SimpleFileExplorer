/**
 * A finger held this long without a menu event from the browser (iOS Safari sends none; Android's comes at ~500 ms)
 * opens the menu as one would (`TouchHold.start`).
 */
const HOLD_MS = 650;
/** How long after the lift of a hold that opened a menu the browser's own late menu event is still dropped. */
const HELD_ECHO_MS = 1000;
/** A held finger moving further than this is scrolling or dragging, not holding. */
const HOLD_SLOP_PX = 10;

/** A finger held on an element with a menu: where, since when; `fired` once the menu event was sent for it. */
interface Hold {
    pointer: number;
    x: number;
    y: number;
    target: Element;
    timer: ReturnType<typeof setTimeout>;
    fired: boolean;
}

/**
 * Long presses on a touch screen, listened to on the whole window: a finger held still on an element with a menu of
 * the app gets a menu event as Android sends one, so iOS reaches the same menus. Made by `ContextMenu`.
 */
export class TouchHold {
    /** The pointer of the last press: a menu opened right after a finger's is a touch one. */
    lastPointer = '';
    private hold: Hold | null = null;
    /** Sending the held finger's own menu event (not to be taken for the browser's). */
    private holding = false;
    /** The click of a finger lifted after its hold opened something: swallowed (the lift is not a tap). */
    private swallowClick = false;
    /** Until when a browser's menu event still belongs to the hold that fired (one sent on or after the lift). */
    private heldUntil = -Infinity;

    /** `hasMenu` says whether an element, or one around it, has a menu of the app. */
    constructor(private readonly hasMenu: (element: HTMLElement) => boolean) {
        const capture = { capture: true, passive: true };
        addEventListener(
            'pointerdown',
            (event) => {
                this.lastPointer = event.pointerType;
                this.start(event);
            },
            capture,
        );
        addEventListener('pointermove', (event) => this.move(event), capture);
        addEventListener('pointerup', (event) => this.lift(event), capture);
        addEventListener('pointercancel', () => this.end(), capture);
        addEventListener('scroll', () => this.end(), capture);
        addEventListener('contextmenu', (event) => this.browserMenu(event), { capture: true });
        addEventListener('click', (event) => this.liftClick(event), { capture: true });
    }

    /**
     * A finger down on an element with a menu of the app: held still for `HOLD_MS` with no menu event from the
     * browser, it gets one (`contextmenu`, `pointerType: 'touch'`) as Android sends, so iOS reaches the same menus
     * (and selects listed items by holding them). Plain links and text keep the browser's own long press.
     */
    private start(event: PointerEvent): void {
        this.end();
        this.swallowClick = false;
        this.heldUntil = -Infinity;
        if (event.pointerType !== 'touch' || !event.isPrimary || !(event.target instanceof Element)) return;
        if (!this.hasMenu(event.target as HTMLElement)) return;
        const { pointerId: pointer, clientX: x, clientY: y, target } = event;
        this.hold = { pointer, x, y, target, fired: false, timer: setTimeout(() => this.fire(), HOLD_MS) };
    }

    private move(event: PointerEvent): void {
        if (
            this.hold &&
            this.hold.pointer === event.pointerId &&
            Math.hypot(event.clientX - this.hold.x, event.clientY - this.hold.y) > HOLD_SLOP_PX
        )
            this.end();
    }

    private fire(): void {
        const hold = this.hold;
        if (!hold || !hold.target.isConnected) return;
        hold.fired = true;
        this.holding = true;
        try {
            hold.target.dispatchEvent(
                new PointerEvent('contextmenu', {
                    bubbles: true,
                    cancelable: true,
                    composed: true,
                    clientX: hold.x,
                    clientY: hold.y,
                    pointerType: 'touch',
                    isPrimary: true,
                }),
            );
        } finally {
            this.holding = false;
        }
    }

    private lift(event: PointerEvent): void {
        const hold = this.hold;
        if (!hold || hold.pointer !== event.pointerId) return;
        this.swallowClick = hold.fired;
        this.heldUntil = hold.fired ? performance.now() + HELD_ECHO_MS : -Infinity;
        this.end();
    }

    private end(): void {
        if (this.hold) clearTimeout(this.hold.timer);
        this.hold = null;
    }

    /**
     * The browser's own menu event for the hold: before ours, it is the one (Android); after, a second one (a Windows
     * touch screen sends it on the lift, a slow phone late), dropped, up to `HELD_ECHO_MS` after the lift.
     */
    private browserMenu(event: MouseEvent): void {
        if (this.holding) return;
        if (!this.hold) {
            if (performance.now() < this.heldUntil) {
                event.preventDefault();
                event.stopImmediatePropagation();
            }
            return;
        }
        if (this.hold.fired) {
            event.preventDefault();
            event.stopImmediatePropagation();
        } else {
            this.end();
        }
    }

    private liftClick(event: MouseEvent): void {
        if (!this.swallowClick) return;
        this.swallowClick = false;
        event.preventDefault();
        event.stopImmediatePropagation();
    }
}

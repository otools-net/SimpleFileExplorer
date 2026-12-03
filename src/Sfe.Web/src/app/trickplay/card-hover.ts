import type { HoverPlayer } from './trickplay-hover.service';

const HOVER_DELAY_MS = 300; // before a hovered thumbnail asks for its trickplay
const HOLD_DELAY_MS = 350; // touch: pressing this long, without sliding, plays the preview
const HOLD_SLOP_PX = 10; // finger movement still counted as holding still
const HOLD_CLICK_MS = 600; // after a hold, the click the browser may send on release is dropped

/** The preview playing among every card: one at a time. */
export interface PlayingPreview {
    /** Stops it; null when none plays. */
    stop: (() => void) | null;
}

/** Where a card's preview plays, what, and by which player. */
export interface CardPreview {
    container: () => HTMLElement;
    path: () => string;
    player: HoverPlayer;
}

/** A hover or a hold under way: its delay's timer, then what stops what it plays. */
interface Hover {
    timer: number;
    stop: (() => void) | null;
    touch: boolean;
}

type Listener = [string, (event: never) => void, boolean?];

/**
 * The hover and hold gestures of one card (TrickplayHoverService.attach): the mouse resting on it, or a finger
 * holding it, plays its preview; a tap still opens it and a scroll cancels the hold.
 */
export class CardHover {
    private hover: Hover | null = null;
    /** Where the finger went down. */
    private origin: { x: number; y: number } | null = null;
    /** The click that follows a hold is dropped. */
    private swallowClick = false;
    private readonly listeners: Listener[] = [
        ['pointerenter', (event: PointerEvent) => this.enter(event)],
        ['pointerleave', (event: PointerEvent) => this.pointerLeave(event)],
        ['pointerdown', (event: PointerEvent) => this.press(event)],
        ['pointermove', (event: PointerEvent) => this.slide(event)],
        ['pointerup', () => this.release()],
        ['pointercancel', () => this.release()],
        // A long press opens the browser's menu for the link (Android), which would end the touch, and selects the
        // item (its menu target, `ContextMenu.fromEvent`): the hold is the preview's. Capturing, so it comes before
        // the item's own handler on the same element (e2e trickplay.spec.ts).
        ['contextmenu', (event: Event) => this.keepHold(event), true],
        // Capturing, so it comes before the link's own handler.
        ['click', (event: MouseEvent) => this.click(event), true],
    ];

    constructor(
        private readonly card: HTMLElement,
        private readonly preview: CardPreview,
        private readonly playing: PlayingPreview,
    ) {}

    /** Starts listening to the card. */
    listen(): void {
        this.card.classList.add('trickplay-holdable');
        for (const [type, listener, capture] of this.listeners)
            this.card.addEventListener(type, listener as EventListener, capture);
    }

    /** Stops what plays and listening to the card. */
    stop(): void {
        this.leave();
        for (const [type, listener, capture] of this.listeners)
            this.card.removeEventListener(type, listener as EventListener, capture);
    }

    private enter(event: PointerEvent): void {
        // Moving across the listing doesn't ask for anything.
        if (event.pointerType !== 'touch' && this.preview.player.enabled()) this.start(HOVER_DELAY_MS, false);
    }

    private pointerLeave(event: PointerEvent): void {
        if (event.pointerType !== 'touch') this.leave();
    }

    private press(event: PointerEvent): void {
        const { player, path } = this.preview;
        if (event.pointerType !== 'touch' || !event.isPrimary || !player.enabled()) return;
        // Asked while the finger rests, so the frames come right after the hold delay.
        void player.ready(path());
        this.origin = { x: event.clientX, y: event.clientY };
        this.start(HOLD_DELAY_MS, true);
    }

    /** A finger sliding before the hold is up is a scroll or a swipe, not a hold. */
    private slide(event: PointerEvent): void {
        const hover = this.hover;
        const origin = this.origin;
        if (!hover?.touch || hover.stop || !origin) return;
        if (Math.hypot(event.clientX - origin.x, event.clientY - origin.y) > HOLD_SLOP_PX) this.leave();
    }

    private keepHold(event: Event): void {
        const hover = this.hover;
        if (hover?.touch && (hover.stop || this.preview.player.isReady(this.preview.path()))) event.preventDefault();
    }

    private click(event: MouseEvent): void {
        if (this.swallowClick) {
            this.swallowClick = false;
            event.preventDefault();
            event.stopImmediatePropagation();
        } else if ((event.target as Element).closest('a')) {
            // Opening the viewer leaves the pointer where it is; the check box and tag button don't.
            this.leave();
        }
    }

    /** Plays the preview after `delay`, unless the hover ended before. */
    private start(delay: number, touch: boolean): void {
        const current: Hover = { timer: 0, stop: null, touch };
        this.hover = current;
        current.timer = setTimeout(async () => {
            const playable = await this.preview.player.ready(this.preview.path());
            if (this.hover === current && playable) this.play(current);
        }, delay);
    }

    /** Stops the preview playing, then plays this card's. */
    private play(current: Hover): void {
        const { player, container, path } = this.preview;
        this.playing.stop?.();
        const stop = player.play(container(), path());
        const stopActive = () => {
            stop();
            if (this.playing.stop === stopActive) this.playing.stop = null;
        };
        current.stop = this.playing.stop = stopActive;
    }

    private leave(): void {
        if (!this.hover) return;
        clearTimeout(this.hover.timer);
        this.hover.stop?.();
        this.hover = null;
    }

    private release(): void {
        if (!this.hover?.touch) return;
        // The hold played the preview: lifting the finger doesn't also open the video.
        if (this.hover.stop) {
            this.swallowClick = true;
            setTimeout(() => (this.swallowClick = false), HOLD_CLICK_MS);
        }
        this.leave();
    }
}

const HINT_MS = 650;

/** Plays an element's `show` animation again from its start. */
export function replayShow(element: HTMLElement): void {
    element.classList.remove('show');
    void element.offsetWidth; // restart the animation
    element.classList.add('show');
}

/** The jumps shown on the video for a moment ("+30 s"), one hint per side. */
export class PlayerHints {
    private readonly timers = new Map<HTMLElement, number>();

    /** Shows `text` in `target`, fading out after a moment. */
    show(target: HTMLElement, text: string): void {
        target.textContent = text;
        replayShow(target);
        clearTimeout(this.timers.get(target));
        this.timers.set(
            target,
            setTimeout(() => target.classList.remove('show'), HINT_MS),
        );
    }

    destroy(): void {
        this.timers.forEach((timer) => clearTimeout(timer));
    }
}

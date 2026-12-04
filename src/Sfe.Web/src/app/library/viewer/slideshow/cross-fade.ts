/** How long the picture that leaves takes to fade out, in milliseconds. */
const FADE_MS = 600;

/**
 * A cross-fade between two pictures of the slideshow: a copy of the picture that leaves is laid over the stage, where
 * it was, and fades out while the next one shows under it. Nothing when the person asked for less motion
 * (`prefers-reduced-motion`), or the browser can't animate.
 */
export class CrossFade {
    private readonly copies = new Set<HTMLElement>();

    /** `stage`'s picture is about to leave: its copy fades out over the next one. */
    leave(stage: HTMLElement): void {
        const picture = stage.querySelector<HTMLImageElement>('img');
        const layer = stage.parentElement;
        if (!picture || !layer || reducedMotion()) return;
        const box = picture.getBoundingClientRect();
        const copy = picture.cloneNode(false) as HTMLImageElement;
        if (typeof copy.animate !== 'function' || !box.width) return;
        copy.removeAttribute('id');
        copy.className = 'slideshow-fade';
        copy.alt = '';
        Object.assign(copy.style, {
            left: `${box.left}px`,
            top: `${box.top}px`,
            width: `${box.width}px`,
            height: `${box.height}px`,
            transform: '',
            visibility: '',
        });
        layer.append(copy);
        this.copies.add(copy);
        const fade = copy.animate([{ opacity: 1 }, { opacity: 0 }], { duration: FADE_MS, easing: 'ease-in-out' });
        fade.onfinish = () => this.remove(copy);
        fade.oncancel = () => this.remove(copy);
    }

    /** Removes the copies still fading (the slideshow ends). */
    clear(): void {
        for (const copy of [...this.copies]) this.remove(copy);
    }

    private remove(copy: HTMLElement): void {
        copy.remove();
        this.copies.delete(copy);
    }
}

function reducedMotion(): boolean {
    return window.matchMedia?.('(prefers-reduced-motion: reduce)').matches ?? false;
}

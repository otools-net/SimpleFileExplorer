/** The custom property that lifts what is at the bottom of the page above the mini player (styles/mini-player.css). */
export const CLEARANCE = '--mini-player-h';

/**
 * Keeps `--mini-player-h` on the root at the bar's height (0 while hidden): the page's end, the selection bar, the
 * operations panel, the toasts and the details panel stay above it. Returns what stops it.
 */
export function keepClearance(host: HTMLElement): () => void {
    const root = document.documentElement.style;
    const place = () => root.setProperty(CLEARANCE, `${Math.round(host.getBoundingClientRect().height)}px`);
    place();
    if (typeof ResizeObserver === 'undefined') return () => root.removeProperty(CLEARANCE);
    // A frame later: the page's layout changing inside the observer's callback would be a "ResizeObserver loop".
    let stopped = false;
    const observer = new ResizeObserver(() => requestAnimationFrame(() => stopped || place()));
    observer.observe(host);
    return () => {
        stopped = true;
        observer.disconnect();
        root.removeProperty(CLEARANCE);
    };
}

/**
 * Pauses the mini player when another video or audio file of the page starts with its sound on (the viewer's player):
 * two at once would mix. Muted previews (hovering a video) don't stop it. Returns what stops it.
 */
export function pauseForOtherMedia(host: HTMLElement): () => void {
    const onPlay = (event: Event) => {
        const media = event.target;
        if (!(media instanceof HTMLMediaElement) || media.muted || host.contains(media)) return;
        host.querySelector('audio')?.pause();
    };
    // Media events don't bubble: listened to on the way down.
    document.addEventListener('play', onPlay, true);
    return () => document.removeEventListener('play', onPlay, true);
}

import { insertUnderMarks } from '../../trickplay/trickplay-hover.service';

/**
 * Plays a Live Photo's video (picture-stacks.md) over its picture in `container`, muted and looping, while its tile
 * is hovered or held: made only then (nothing is fetched before), shown once it can play, removed by the function
 * returned. A video the browser can't play leaves the picture as it is.
 */
export function playMotion(container: HTMLElement, url: string): () => void {
    const video = Object.assign(document.createElement('video'), {
        className: 'animated-hover motion-hover',
        muted: true,
        loop: true,
        playsInline: true,
        preload: 'auto',
        hidden: true,
    });
    const loading = Object.assign(document.createElement('span'), {
        className: 'trickplay-hover-progress animated-hover-loading',
    });
    loading.appendChild(document.createElement('span'));
    video.oncanplay = () => {
        video.hidden = false;
        loading.remove();
        void video.play().catch(() => undefined);
    };
    video.onerror = () => {
        video.remove();
        loading.remove();
    };
    video.src = url;
    insertUnderMarks(container, video, loading);
    return () => {
        video.oncanplay = video.onerror = null;
        video.remove();
        loading.remove();
        // Emptied, so the browser stops downloading it (pages without media support, such as tests, may throw).
        video.removeAttribute('src');
        try {
            video.load();
        } catch {
            // nothing was loading
        }
    };
}

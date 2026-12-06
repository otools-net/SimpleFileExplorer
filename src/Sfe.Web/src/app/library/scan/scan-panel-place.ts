import { afterRenderEffect, DestroyRef, inject } from '@angular/core';

/**
 * The scan panel sticks under the top bar: its height (0 while hidden) is `--scan-panel-h`, which puts the compact
 * location bar below it. Coming in (a scan started elsewhere, found by a poll, or its status read after the listing)
 * or growing, it pushes the listing down under a finger: the page scrolls by as much, unless the browser already did
 * (scroll anchoring, Chrome once scrolled), and the panel covers the top instead (e2e selection.spec.ts, a long press).
 *
 * Done right after Angular has drawn the panel, in the same task (`rendered` names the signals that change it), and
 * again when its size or the page's changes (a ResizeObserver). The observer alone came a frame late: the frame's
 * animation callbacks, and a tap at that moment, found the listing moved by the panel's height (e2e listing.spec.ts).
 * Runs in an injection context.
 */
export function keepListingInPlace(panel: HTMLElement, rendered: () => unknown): void {
    if (typeof ResizeObserver === 'undefined') return;
    const root = document.documentElement.style;
    const listingTop = () => document.querySelector('sfe-listing')?.getBoundingClientRect().top ?? null;
    let height = 0;
    // Where the listing was before the panel moved it.
    let top = listingTop();
    const settle = () => {
        const next = panel.getBoundingClientRect().height;
        if (next !== height) root.setProperty('--scan-panel-h', `${next}px`);
        const now = listingTop();
        if (next > height && top !== null && now !== null && Math.abs(now - top - (next - height)) < 1)
            scrollBy(0, next - height);
        height = next;
        top = listingTop();
    };
    afterRenderEffect(() => {
        rendered();
        settle();
    });
    const observer = new ResizeObserver(settle);
    observer.observe(panel);
    observer.observe(document.body);
    const scrolled = () => (top = listingTop());
    addEventListener('scroll', scrolled, { passive: true });
    inject(DestroyRef).onDestroy(() => {
        observer.disconnect();
        removeEventListener('scroll', scrolled);
        root.removeProperty('--scan-panel-h');
    });
}

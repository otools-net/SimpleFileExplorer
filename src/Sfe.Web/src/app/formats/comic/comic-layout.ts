/*
 * How a comic's pages are laid out and turned (comic-reader.md): pure functions, tested without a page.
 */

/** One page at a time, two side by side (spreads), or all of them one under the other. */
export type ComicMode = 'single' | 'double' | 'scroll';

/** Pages as wide as the window, as tall as it, or at their own size. */
export type ComicFit = 'width' | 'height' | 'original';

/** What a gesture or a key asks: the page before or after (in reading order), or nothing. */
export type ComicTurn = -1 | 1 | 0;

/**
 * The views of a comic of `count` pages, each a list of the pages shown together (indexes from 0, in reading order).
 * Two pages side by side: the cover alone, then pairs; a page wider than tall (a spread drawn as one picture, `wide`)
 * stands alone, and so does a page whose partner would be one. Other modes: a page per view.
 */
export function comicViews(count: number, mode: ComicMode, wide: (page: number) => boolean): number[][] {
    if (mode !== 'double') return Array.from({ length: count }, (_, page) => [page]);
    const views: number[][] = count > 0 ? [[0]] : [];
    for (let page = 1; page < count;) {
        const alone = wide(page) || page + 1 >= count || wide(page + 1);
        views.push(alone ? [page] : [page, page + 1]);
        page += alone ? 1 : 2;
    }
    return views;
}

/** The index of the view showing `page` (the last view past the end, the first before the start). */
export function viewOf(views: readonly (readonly number[])[], page: number): number {
    let low = 0;
    let high = views.length - 1;
    // The views hold the pages in order: a binary search on their first page.
    while (low < high) {
        const middle = Math.ceil((low + high) / 2);
        if (views[middle][0] <= page) low = middle;
        else high = middle - 1;
    }
    return Math.max(0, low);
}

/**
 * What a turn towards the left or the right of the screen means: the page after on the right when read left to right,
 * on the left when read right to left (manga).
 */
export function turnOf(side: 'left' | 'right', rightToLeft: boolean): ComicTurn {
    const forward = side === 'right' ? !rightToLeft : rightToLeft;
    return forward ? 1 : -1;
}

/** A tap at `x` on a stage of `width`: its outer thirds turn the page (towards that side), the middle does nothing. */
export function tapTurn(x: number, width: number, rightToLeft: boolean): ComicTurn {
    if (width <= 0) return 0;
    if (x < width / 3) return turnOf('left', rightToLeft);
    if (x > (width * 2) / 3) return turnOf('right', rightToLeft);
    return 0;
}

/** A finger that moved `dx`, `dy`: a swipe sideways turns the page (the finger going left shows what is right). */
export function swipeTurn(dx: number, dy: number, rightToLeft: boolean): ComicTurn {
    if (Math.abs(dx) < 50 || Math.abs(dx) < Math.abs(dy) * 1.5) return 0;
    return turnOf(dx < 0 ? 'right' : 'left', rightToLeft);
}

/** The pages to load ahead of `view` (the next few, and the one before): what is read next shows at once. */
export function pagesToPrefetch(views: readonly (readonly number[])[], view: number, ahead = 3): number[] {
    const shown = views[view] ?? [];
    const last = shown.length ? shown[shown.length - 1] : -1;
    const count = views.length ? views[views.length - 1][views[views.length - 1].length - 1] + 1 : 0;
    const next = Array.from({ length: ahead }, (_, i) => last + 1 + i).filter((page) => page < count);
    const before = shown.length && shown[0] > 0 ? [shown[0] - 1] : [];
    return [...next, ...before];
}

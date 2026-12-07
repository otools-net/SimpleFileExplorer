import { comicViews, pagesToPrefetch, swipeTurn, tapTurn, turnOf, viewOf } from './comic-layout';

describe('comic layout', () => {
    it('shows a page per view, or the cover alone then pairs, a wide page alone', () => {
        expect(comicViews(3, 'single', () => false)).toEqual([[0], [1], [2]]);
        expect(comicViews(3, 'scroll', () => false)).toEqual([[0], [1], [2]]);
        expect(comicViews(6, 'double', () => false)).toEqual([[0], [1, 2], [3, 4], [5]]);
        // Page 3 is a spread drawn as one picture: it stands alone, and so does page 2 before it.
        expect(comicViews(7, 'double', (page) => page === 3)).toEqual([[0], [1, 2], [3], [4, 5], [6]]);
        expect(comicViews(5, 'double', (page) => page === 2)).toEqual([[0], [1], [2], [3, 4]]);
        expect(comicViews(0, 'double', () => false)).toEqual([]);
    });

    it('finds the view of a page, whatever page of a pair it is', () => {
        const views = comicViews(6, 'double', () => false);
        expect([0, 1, 2, 3, 4, 5].map((page) => viewOf(views, page))).toEqual([0, 1, 1, 2, 2, 3]);
        expect(viewOf(views, 99), 'past the end: the last').toBe(3);
        expect(viewOf([], 3)).toBe(0);
    });

    it('turns towards the side asked, the next page on the left when read right to left', () => {
        expect([turnOf('right', false), turnOf('left', false)]).toEqual([1, -1]);
        expect([turnOf('right', true), turnOf('left', true)]).toEqual([-1, 1]);
        expect([tapTurn(10, 300, false), tapTurn(150, 300, false), tapTurn(290, 300, false)]).toEqual([-1, 0, 1]);
        expect(tapTurn(10, 300, true), 'manga: a tap on the left goes on').toBe(1);
        expect(swipeTurn(-120, 10, false), 'the finger going left shows the next page').toBe(1);
        expect(swipeTurn(-120, 10, true)).toBe(-1);
        expect(swipeTurn(-30, 0, false), 'too short').toBe(0);
        expect(swipeTurn(-80, 90, false), 'more down than sideways: a scroll').toBe(0);
    });

    it('loads the next three pages ahead and the one before', () => {
        const views = comicViews(10, 'double', () => false);
        expect(pagesToPrefetch(views, 1)).toEqual([3, 4, 5, 0]);
        expect(pagesToPrefetch(views, viewOf(views, 9))).toEqual([8]);
        expect(
            pagesToPrefetch(
                comicViews(3, 'single', () => false),
                0,
            ),
        ).toEqual([1, 2]);
    });
});

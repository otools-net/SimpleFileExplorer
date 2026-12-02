import { inStreak, nextStreak } from './seek-streak';

describe('seek streak', () => {
    it('adds the steps of seeks one way while they follow within 700 ms', () => {
        const first = nextStreak(null, 1, 10, 1000);
        expect(first).toEqual({ direction: 1, total: 10, until: 1700 });
        const second = nextStreak(first, 1, 10, 1500);
        expect(second).toEqual({ direction: 1, total: 20, until: 2200 });
        expect(nextStreak(second, 1, 10, 2200)).toEqual({ direction: 1, total: 10, until: 2900 });
    });

    it('starts again the other way', () => {
        const forward = nextStreak(null, 1, 10, 1000);
        expect(nextStreak(forward, -1, 10, 1100)).toEqual({ direction: -1, total: 10, until: 1800 });
    });

    it('says whether a run one way is still going on', () => {
        const streak = nextStreak(null, -1, 5, 0);
        expect(inStreak(streak, -1, 699)).toBe(true);
        expect(inStreak(streak, -1, 700)).toBe(false);
        expect(inStreak(streak, 1, 100)).toBe(false);
        expect(inStreak(null, -1, 100)).toBe(false);
    });
});

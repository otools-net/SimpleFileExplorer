import { clampAxis } from './clamp-axis';

describe('clampAxis', () => {
    it('centres a picture that fits, wherever it was asked to go', () => {
        expect(clampAxis(-50, 1000, 600)).toBe(200);
        expect(clampAxis(300, 1000, 1000)).toBe(0);
    });

    it('keeps a larger picture where it is asked, never leaving a gap at either edge', () => {
        expect(clampAxis(-300, 1000, 1600)).toBe(-300);
        expect(clampAxis(100, 1000, 1600)).toBe(0);
        expect(clampAxis(-900, 1000, 1600)).toBe(-600);
    });
});

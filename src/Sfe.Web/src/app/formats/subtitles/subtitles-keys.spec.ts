import { movedCue } from './subtitles-keys';

describe('movedCue', () => {
    it('moves by one, by a page, and to the ends, kept inside the list', () => {
        expect(movedCue('ArrowDown', 3, 10, 4)).toBe(4);
        expect(movedCue('ArrowUp', 3, 10, 4)).toBe(2);
        expect(movedCue('PageDown', 3, 10, 4)).toBe(7);
        expect(movedCue('PageDown', 8, 10, 4)).toBe(9);
        expect(movedCue('PageUp', 3, 10, 4)).toBe(0);
        expect(movedCue('Home', 3, 10, 4)).toBe(0);
        expect(movedCue('End', 3, 10, 4)).toBe(9);
        expect(movedCue('ArrowUp', 0, 10, 4)).toBe(0);
        expect(movedCue('ArrowDown', 9, 10, 4)).toBe(9);
    });

    it('starts at the first cue when none is selected', () => {
        expect(movedCue('ArrowDown', -1, 10, 4)).toBe(0);
        expect(movedCue('ArrowUp', -1, 10, 4)).toBe(0);
        expect(movedCue('PageDown', -1, 10, 4)).toBe(4);
    });

    it('leaves other keys alone', () => {
        expect(movedCue('Enter', 3, 10, 4)).toBeNull();
        expect(movedCue('a', 3, 10, 4)).toBeNull();
    });
});

import { followEntry, goToLineEntry, partsEntry, wrapEntry } from './text-menus';

describe('text view menus', () => {
    const moves = () => ({ open: vi.fn(), previous: vi.fn() });
    const disabled = (entry: ReturnType<typeof partsEntry>) =>
        entry.submenu!().map((choice) => [choice.id, choice.disabled]);

    it('opens the start, the part before, the part after and the end', () => {
        const move = moves();
        const [start, previous, next, end] = partsEntry({ offset: 100, end: 200, size: 500 }, false, move).submenu!();
        start.run!();
        previous.run!();
        next.run!();
        end.run!();
        expect(move.open.mock.calls).toEqual([[0], [200], [-1]]);
        expect(move.previous).toHaveBeenCalledOnce();
    });

    it('greys the way back at the start and the way on at the end', () => {
        expect(disabled(partsEntry({ offset: 0, end: 200, size: 500 }, false, moves()))).toEqual([
            ['part-start', true],
            ['part-previous', true],
            ['part-next', false],
            ['part-end', false],
        ]);
        expect(disabled(partsEntry({ offset: 300, end: 500, size: 500 }, false, moves()))).toEqual([
            ['part-start', false],
            ['part-previous', false],
            ['part-next', true],
            ['part-end', true],
        ]);
    });

    it('greys every part while one loads, or when the file is read whole', () => {
        for (const entry of [
            partsEntry({ offset: 100, end: 200, size: 500 }, true, moves()),
            partsEntry(null, false, moves()),
        ])
            expect(disabled(entry).every(([, off]) => off)).toBe(true);
    });

    it('checks Follow and Wrap when on, and greys Go to line until the text is shown', () => {
        expect(followEntry(true, () => {}).checked).toBe(true);
        expect(wrapEntry(false, () => {}).checked).toBe(false);
        expect(goToLineEntry(true, () => {}).disabled).toBe(true);
        expect(goToLineEntry(false, () => {}).shortcut).toBe('Ctrl+Alt+G');
    });
});

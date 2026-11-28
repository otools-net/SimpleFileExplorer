import { DEFAULT_LAYOUT, formatLayout, keepUnseen, parseLayout } from './dashboard-layout';
import { addCard, moveInColumn, moveToNextColumn, removeCard } from './dashboard-moves';

describe('dashboard layouts', () => {
    describe('as text', () => {
        it('reads columns of ids, the default when empty', () => {
            expect(parseLayout('files, places|recent,,storage')).toEqual({
                columns: [
                    ['files', 'places'],
                    ['recent', 'storage'],
                ],
            });
            expect(parseLayout('')).toBe(DEFAULT_LAYOUT);
            expect(parseLayout(undefined)).toBe(DEFAULT_LAYOUT);
            expect(parseLayout('|')).toEqual({ columns: [[], []] });
        });

        it('writes them back, every column present', () => {
            expect(formatLayout([['files', 'places'], ['recent']])).toBe('files,places|recent');
            expect(formatLayout([[], []])).toBe('|');
            expect(formatLayout([['files']])).toBe('files|');
            expect(parseLayout(formatLayout(DEFAULT_LAYOUT.columns))).toEqual(DEFAULT_LAYOUT);
        });

        it('keeps the cards the session was not shown at the end of their column', () => {
            const original = {
                columns: [
                    ['files', 'later', 'scan'],
                    ['tasks', 'recent'],
                ],
            };
            const seen = new Set(['files', 'recent', 'scan']);
            expect(keepUnseen([['recent'], ['files']], original, seen)).toEqual([
                ['recent', 'later'],
                ['files', 'tasks'],
            ]);
        });
    });

    describe('moves', () => {
        const columns = [
            ['a', 'b', 'c'],
            ['d', 'e'],
        ];

        it('moves a card up or down in its column, not past its ends', () => {
            expect(moveInColumn(columns, 'b', -1)).toEqual([
                ['b', 'a', 'c'],
                ['d', 'e'],
            ]);
            expect(moveInColumn(columns, 'b', 1)).toEqual([
                ['a', 'c', 'b'],
                ['d', 'e'],
            ]);
            expect(moveInColumn(columns, 'a', -1)).toEqual(columns);
            expect(moveInColumn(columns, 'e', 1)).toEqual(columns);
            expect(columns).toEqual([
                ['a', 'b', 'c'],
                ['d', 'e'],
            ]);
        });

        it('moves a card to the other column at the same height, or at its end', () => {
            expect(moveToNextColumn(columns, 'b')).toEqual([
                ['a', 'c'],
                ['d', 'b', 'e'],
            ]);
            expect(moveToNextColumn(columns, 'c')).toEqual([
                ['a', 'b'],
                ['d', 'e', 'c'],
            ]);
            expect(moveToNextColumn(columns, 'e')).toEqual([['a', 'e', 'b', 'c'], ['d']]);
        });

        it('removes a card and adds one to the shorter column', () => {
            expect(removeCard(columns, 'a')).toEqual([
                ['b', 'c'],
                ['d', 'e'],
            ]);
            expect(addCard(columns, 'f')).toEqual([
                ['a', 'b', 'c'],
                ['d', 'e', 'f'],
            ]);
            expect(addCard([[], []], 'f')).toEqual([['f'], []]);
            expect(addCard(columns, 'a')).toEqual(columns);
        });
    });
});

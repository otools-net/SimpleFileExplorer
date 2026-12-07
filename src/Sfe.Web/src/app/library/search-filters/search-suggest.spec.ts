import { applySuggestion, wordAt } from './search-suggest';

describe('search-suggest', () => {
    it('finds the word around the caret, up to the caret', () => {
        expect(wordAt('cats ho', 7)).toEqual({ start: 5, end: 7, text: 'ho' });
        expect(wordAt('cats holiday', 7)).toEqual({ start: 5, end: 12, text: 'ho' });
        expect(wordAt('t:"science fi', 13)).toEqual({ start: 0, end: 13, text: 't:"science fi' });
        expect(wordAt('cats ', 5)).toBeNull();
    });

    it('replaces the word, with a space after a complete term at the end', () => {
        const word = { start: 5, end: 7, text: 'ho' };

        expect(applySuggestion('cats ho', word, { kind: 'tag', text: 't:Holiday', label: 'Holiday' })).toEqual({
            value: 'cats t:Holiday ',
            caret: 15,
        });
        expect(applySuggestion('cats ho dogs', word, { kind: 'term', text: 'hour:', label: 'hour:' })).toEqual({
            value: 'cats hour: dogs',
            caret: 10,
        });
    });

    it('leaves the caret after a term name, for its value', () => {
        expect(
            applySuggestion('ta', { start: 0, end: 2, text: 'ta' }, { kind: 'term', text: 'taken:', label: 'taken:' }),
        ).toEqual({ value: 'taken:', caret: 6 });
    });
});

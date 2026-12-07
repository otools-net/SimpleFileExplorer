import { explain, parseQuery, Segment } from './search-explain';

/** The explanation as plain text, terms in [brackets] and logical words in CAPITALS. */
function words(segments: Segment[]): string {
    return segments
        .map((segment) =>
            segment.kind === 'term'
                ? `[${segment.value}]`
                : segment.kind === 'op'
                  ? segment.word.toUpperCase()
                  : segment.text,
        )
        .join('');
}

const sentence = (query: string) => words(explain(query, '').sentence);
const all = 'Finds files in the whole library';

describe('search explanation of the descriptions (mirrors NoteFilter)', () => {
    it('words a text, a quoted phrase, and whether files have a description', () => {
        expect(sentence('desc:beach')).toBe(`${all} whose description contains [beach].`);
        expect(sentence('DESC:"by the sea"')).toBe(`${all} whose description contains [by the sea].`);
        expect(sentence('-desc:beach')).toBe(`${all} NOT whose description contains [beach].`);
        expect(sentence('desc:yes')).toBe(`${all} with a description.`);
        expect(sentence('desc:no')).toBe(`${all} without a description.`);
        expect(sentence('-desc:yes')).toBe(`${all} without a description.`);
        expect(sentence('desc:"yes"')).toBe(`${all} whose description contains [yes].`);
    });

    it('ignores an empty term, as the server does, never searching it as a word', () => {
        for (const typed of ['desc:', 'desc:""']) {
            expect(sentence(`${typed} holiday`)).toBe(`${all} with [holiday] in their name.`);
            expect(parseQuery(typed).notes.map(words)).toEqual([
                `[${typed}] is ignored (try [desc:beach] or [desc:yes]).`,
            ]);
        }
    });

    it('says that a description is shared, and what an excluded text also finds', () => {
        const shared = 'A file has one description, which is the same for everyone in this space.';
        const excluded = 'An excluded text also finds the files that have no description.';
        expect(explain('desc:beach', '').notes.map(words)).toEqual([shared]);
        expect(explain('-desc:beach', '').notes.map(words)).toEqual([shared, excluded]);
    });
});

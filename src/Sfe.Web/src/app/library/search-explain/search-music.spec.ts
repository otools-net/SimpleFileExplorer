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

describe('search explanation of the music tags (mirrors MusicFilter)', () => {
    it('words the artist, the album and the genre', () => {
        expect(sentence('artist:"Nina Simone"')).toBe(`${all} by an artist whose name contains [Nina Simone].`);
        expect(sentence('ALBUM:blue')).toBe(`${all} on an album whose title contains [blue].`);
        expect(sentence('-genre:jazz')).toBe(`${all} NOT of a genre that contains [jazz].`);
    });

    it('words the year: alone, with an operator, or a range', () => {
        expect(sentence('year:1994')).toBe(`${all} released in [1994].`);
        expect(sentence('year:=1994')).toBe(`${all} released in [1994].`);
        expect(sentence('year:<2000')).toBe(`${all} released before [2000].`);
        expect(sentence('year:<=2000')).toBe(`${all} released in or before [2000].`);
        expect(sentence('year:>2000')).toBe(`${all} released after [2000].`);
        expect(sentence('year:>=2000')).toBe(`${all} released in or after [2000].`);
        expect(sentence('year:1990..1999 e:flac')).toBe(
            `${all} released from [1990] to [1999] AND with the extension [.flac].`,
        );
    });

    it('ignores malformed terms, as the server does, never searching them as words', () => {
        for (const typed of ['artist:', 'album:""', 'year:soon', 'year:1999..1990', 'year:12345', 'year:..1990']) {
            expect(sentence(`${typed} holiday`)).toBe(`${all} with [holiday] in their name.`);
            expect(parseQuery(typed).notes.map(words)).toEqual([
                `[${typed}] is ignored (try [artist:"Nina Simone"], [album:blue], [genre:jazz] or [year:1990..1999]).`,
            ]);
        }
    });

    it('says where the tags come from, and what an excluded one also finds', () => {
        const source =
            'The artist, the album, the genre and the year come from the tags that SFE reads in audio files. ' +
            'The artist can also be the artist of the whole album.';
        const excluded =
            "An excluded artist, album, genre or year also finds the files that don't have one, such as photos, " +
            "or audio files whose tags SFE hasn't read yet.";
        expect(explain('artist:nina', '').notes.map(words)).toEqual([source]);
        expect(explain('-year:<2000', '').notes.map(words)).toEqual([source, excluded]);
    });
});

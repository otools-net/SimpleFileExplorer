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

/** A date as the explanation shows it, in the browser's language. */
function shown(year: number, month?: number, day?: number): string {
    const options: Intl.DateTimeFormatOptions = day
        ? { dateStyle: 'long' }
        : month
          ? { year: 'numeric', month: 'long' }
          : { year: 'numeric' };
    return new Intl.DateTimeFormat(undefined, { ...options, timeZone: 'UTC' }).format(
        Date.UTC(year, (month ?? 1) - 1, day ?? 1),
    );
}

describe('search explanation of the photo details (mirrors PhotoFilter and TakenPeriod)', () => {
    it('words the date taken: a year or a month "in", a day "on", operators and ranges', () => {
        expect(sentence('taken:2024')).toBe(`${all} taken in [${shown(2024)}].`);
        expect(sentence('TAKEN:2024-7')).toBe(`${all} taken in [${shown(2024, 7)}].`);
        expect(sentence('taken:=2024-07-01')).toBe(`${all} taken on [${shown(2024, 7, 1)}].`);
        expect(sentence('taken:<2024')).toBe(`${all} taken before [${shown(2024)}].`);
        expect(sentence('taken:<=2024-07')).toBe(`${all} taken by the end of [${shown(2024, 7)}].`);
        expect(sentence('taken:>2024')).toBe(`${all} taken after [${shown(2024)}].`);
        expect(sentence('taken:>=2024')).toBe(`${all} taken from [${shown(2024)}] onwards.`);
        expect(sentence('taken:2024-07-01..2024-07-31')).toBe(
            `${all} taken from [${shown(2024, 7, 1)}] to [${shown(2024, 7, 31)}].`,
        );
        expect(sentence('-taken:2024')).toBe(`${all} NOT taken in [${shown(2024)}].`);
    });

    it('words the camera, the ISO and the location', () => {
        expect(sentence('camera:"EOS 5D"')).toBe(`${all} taken with a camera whose make or model contains [EOS 5D].`);
        expect(sentence('-camera:fuji')).toBe(`${all} NOT taken with a camera whose make or model contains [fuji].`);
        expect(sentence('iso:>3200')).toBe(`${all} taken at an ISO above [3200].`);
        expect(sentence('iso:=800')).toBe(`${all} taken at ISO [800].`);
        expect(sentence('iso:<=100 e:jpg')).toBe(
            `${all} taken at an ISO of at most [100] AND with the extension [.jpg].`,
        );
        expect(sentence('gps:yes')).toBe(`${all} that say where they were taken.`);
        expect(sentence('-gps:yes')).toBe(`${all} that don't say where they were taken.`);
        expect(sentence('gps:no')).toBe(`${all} that don't say where they were taken.`);
    });

    it('ignores malformed terms, as the server does, never searching them as words', () => {
        for (const typed of [
            'taken:July',
            'taken:2024-13',
            'taken:2023-02-29',
            'taken:2024-07..2024-06',
            'taken:..2024',
            'taken:9999',
            'iso:high',
            'gps:maybe',
            'camera:""',
        ]) {
            expect(sentence(`${typed} holiday`)).toBe(`${all} with [holiday] in their name.`);
            expect(parseQuery(typed).notes.map(words)).toEqual([
                `[${typed}] is ignored (try [taken:2024-07], [camera:"X100V"], [iso:>3200] or [gps:yes]).`,
            ]);
        }
    });

    it('says where the details come from, and what an excluded one also finds', () => {
        const source =
            'The date taken, the camera, the ISO and the location come from the details that SFE reads in photos ' +
            "and videos. The date is the time that the camera's clock showed where the photo was taken.";
        const excluded =
            "An excluded date taken, camera or ISO also finds the files that don't have one, such as documents, " +
            "or photos whose details SFE hasn't read yet.";
        expect(explain('taken:2024', '').notes.map(words)).toEqual([source]);
        expect(explain('-iso:>3200', '').notes.map(words)).toEqual([source, excluded]);
        expect(explain('-gps:yes', '').notes.map(words)).toEqual([source]);
        expect(explain('holiday', '').notes).toEqual([]);
    });
});

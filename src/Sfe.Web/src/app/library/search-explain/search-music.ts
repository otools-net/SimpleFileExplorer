import { not, phrase, Segment, slot, term, text } from './search-segments';

/*
 * The tags read from audio files in a search (`artist:`, `album:`, `genre:`, `year:`), parsed as
 * MusicFilter.TryParse (Sfe.Core/Search/) reads them, and put into words.
 */

const PREFIXES = ['artist:', 'album:', 'genre:', 'year:'];
const YEAR_PATTERN = /^(<=|>=|<|>|=)?([0-9]{1,4})$/;
const YEAR_RANGE = /^([0-9]{1,4})\.\.([0-9]{1,4})$/;

export type MusicClause =
    | { kind: 'artist' | 'album' | 'genre'; value: string; token: string; negated: boolean }
    | { kind: 'year'; op: string; year: number; until: number | null; token: string; negated: boolean };

/** What a text term looks in, around the text typed (`value`). */
const TEXT_PHRASES: Record<'artist' | 'album' | 'genre', () => string> = {
    artist: () => $localize`by an artist whose name contains ${slot('value')}:value:`,
    album: () => $localize`on an album whose title contains ${slot('value')}:value:`,
    genre: () => $localize`of a genre that contains ${slot('value')}:value:`,
};

/** How a year of release compares, around the year typed (`year`). */
const YEAR_PHRASES: Record<string, () => string> = {
    '<': () => $localize`released before ${slot('year')}:year:`,
    '<=': () => $localize`released in or before ${slot('year')}:year:`,
    '>': () => $localize`released after ${slot('year')}:year:`,
    '>=': () => $localize`released in or after ${slot('year')}:year:`,
    '': () => $localize`released in ${slot('year')}:year:`,
};

/**
 * The clause of an `artist:`, `album:`, `genre:` or `year:` term; `ignored` (with a note) when it is malformed, as
 * the server ignores it, never searched as a word; null for any other term.
 */
export function readMusic(
    body: string,
    token: string,
    negated: boolean,
    notes: Segment[][],
): MusicClause | 'ignored' | null {
    const lower = body.toLowerCase();
    const prefix = PREFIXES.find((p) => lower.startsWith(p));
    if (!prefix) return null;
    const value = body.slice(prefix.length);
    const clause = prefix === 'year:' ? parseYear(value, token, negated) : parseText(prefix, value, token, negated);
    if (clause) return clause;
    notes.push(ignoredMusicNote(token, negated));
    return 'ignored';
}

function parseText(prefix: string, value: string, token: string, negated: boolean): MusicClause | null {
    const typed = value.replaceAll('"', '').trim();
    const kind = prefix.slice(0, -1) as 'artist' | 'album' | 'genre';
    return typed ? { kind, value: typed, token, negated } : null;
}

/** Like MusicFilter.ReadYear: a year with an operator, or two years joined by `..` (the first not after the last). */
function parseYear(value: string, token: string, negated: boolean): MusicClause | null {
    const range = YEAR_RANGE.exec(value);
    if (range) {
        const [first, last] = [Number(range[1]), Number(range[2])];
        return first <= last ? { kind: 'year', op: '', year: first, until: last, token, negated } : null;
    }
    const match = YEAR_PATTERN.exec(value);
    if (!match) return null;
    const op = match[1] === '=' ? '' : (match[1] ?? '');
    return { kind: 'year', op, year: Number(match[2]), until: null, token, negated };
}

/** The note saying that a malformed music term is ignored, with terms that work. */
function ignoredMusicNote(token: string, negated: boolean): Segment[] {
    return phrase(
        $localize`${slot('typed')}:typed: is ignored (try ${slot('a')}:a:, ${slot('b')}:b:, ${slot('c')}:c: \
or ${slot('d')}:d:).`,
        {
            typed: term(token, 'size', negated),
            a: term('artist:"Nina Simone"', 'text'),
            b: term('album:blue', 'text'),
            c: term('genre:jazz', 'text'),
            d: term('year:1990..1999', 'size'),
        },
    );
}

/** "by an artist whose name contains “Nina”", "NOT released before 2000", "released from 1990 to 1999". */
export function musicPhrase(clause: MusicClause): Segment[] {
    if (clause.kind !== 'year')
        return [
            ...not(clause.negated),
            ...phrase(TEXT_PHRASES[clause.kind](), {
                value: term(clause.value, 'text', clause.negated, clause.token),
            }),
        ];
    const value = (year: number) => term(String(year), 'size', clause.negated, clause.token);
    if (clause.until !== null)
        return [
            ...not(clause.negated),
            ...phrase($localize`released from ${slot('from')}:from: to ${slot('to')}:to:`, {
                from: value(clause.year),
                to: value(clause.until),
            }),
        ];
    return [...not(clause.negated), ...phrase(YEAR_PHRASES[clause.op](), { year: value(clause.year) })];
}

/** The notes on music terms: where the tags come from, and what an excluded one finds. */
export function musicNotes(clauses: MusicClause[]): Segment[][] {
    const notes: Segment[][] = [];
    if (clauses.length)
        notes.push([
            text($localize`The artist, the album, the genre and the year come from the tags that SFE reads in audio \
files. The artist can also be the artist of the whole album.`),
        ]);
    if (clauses.some((clause) => clause.negated))
        notes.push([
            text($localize`An excluded artist, album, genre or year also finds the files that don't have one, such as \
photos, or audio files whose tags SFE hasn't read yet.`),
        ]);
    return notes;
}

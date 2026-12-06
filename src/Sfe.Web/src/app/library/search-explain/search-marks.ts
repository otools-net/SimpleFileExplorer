import { ignoredNote } from './search-notes';
import { not, OPS, phrase, Segment, slot, term, text } from './search-segments';

/*
 * The account's favourites, the files' ratings and what the account watched or read in a search (`fav:`,
 * `rating:`, `watched:` and its other name `read:`), parsed as MarkFilter.TryParse (Sfe.Core/Search/MarkFilter.cs)
 * reads them, and put into words.
 */

const RATING_PATTERN = /^(<=|>=|<|>|=)?([0-5])$/;

/**
 * `fav:yes` / `fav:no`, `watched:yes` / `watched:no`, or `rating:` with its comparison and stars (0 with no operator:
 * not rated).
 */
export type MarkClause =
    | { kind: 'favourite'; wanted: boolean; token: string; negated: boolean }
    | { kind: 'watched'; wanted: boolean; token: string; negated: boolean; read?: boolean }
    | { kind: 'rating'; op: string; stars: number; token: string; negated: boolean };

/** How a rating compares, around the stars typed (`stars`). */
const RATING_PHRASES: Record<string, () => string> = {
    '<': () => $localize`rated less than ${slot('stars')}:stars:`,
    '<=': () => $localize`rated ${slot('stars')}:stars: or less`,
    '>': () => $localize`rated more than ${slot('stars')}:stars:`,
    '>=': () => $localize`rated ${slot('stars')}:stars: or more`,
    '': () => $localize`rated ${slot('stars')}:stars:`,
};

/**
 * The clause of a `fav:` or `rating:` term; `ignored` (with a note) when it is malformed, as the server ignores it,
 * never searched as a word; null for any other term.
 */
export function readMark(
    body: string,
    token: string,
    negated: boolean,
    notes: Segment[][],
): MarkClause | 'ignored' | null {
    const lower = body.toLowerCase();
    if (!['fav:', 'rating:', 'watched:', 'read:'].some((prefix) => lower.startsWith(prefix))) return null;
    const mark = parseMark(body, token, negated);
    if (mark) return mark;
    notes.push(ignoredNote('mark', token, negated));
    return 'ignored';
}

/** The clause of a `fav:`, `watched:` or `rating:` term; null when it is malformed (the server ignores it). */
export function parseMark(body: string, token: string, negated: boolean): MarkClause | null {
    const lower = body.toLowerCase();
    if (lower.startsWith('watched:') || lower.startsWith('read:')) {
        const read = lower.startsWith('read:');
        const value = lower.slice(read ? 5 : 8);
        return value === 'yes' || value === 'no'
            ? { kind: 'watched', wanted: value === 'yes', token, negated, ...(read && { read }) }
            : null;
    }
    if (lower.startsWith('fav:')) {
        const value = lower.slice(4);
        return value === 'yes' || value === 'no'
            ? { kind: 'favourite', wanted: value === 'yes', token, negated }
            : null;
    }
    const value = lower.slice(7);
    if (value === 'none') return { kind: 'rating', op: '', stars: 0, token, negated };
    const match = RATING_PATTERN.exec(value);
    if (!match) return null;
    const op = match[1] === '=' ? '' : (match[1] ?? '');
    return { kind: 'rating', op, stars: Number(match[2]), token, negated };
}

/** "among your favourites", "that you watched", "NOT rated 4 stars or more", "that nobody rated". */
export function markPhrase(clause: MarkClause): Segment[] {
    if (clause.kind === 'watched') {
        const watched = clause.wanted !== clause.negated;
        const toTheEnd = term(
            clause.read ? $localize`read to the end` : $localize`watched to the end`,
            'tag',
            !watched,
            clause.token,
        );
        return watched
            ? phrase($localize`that you ${slot('watched')}:watched:`, { watched: toTheEnd })
            : phrase($localize`that you have ${slot('not')}:not: ${slot('watched')}:watched:`, {
                  not: OPS.not(),
                  watched: toTheEnd,
              });
    }
    if (clause.kind === 'favourite') {
        const among = clause.wanted !== clause.negated;
        const favourites = term($localize`your favourites`, 'tag', !among, clause.token);
        return among
            ? phrase($localize`among ${slot('favourites')}:favourites:`, { favourites })
            : phrase($localize`${slot('not')}:not: among ${slot('favourites')}:favourites:`, {
                  not: OPS.not(),
                  favourites,
              });
    }
    if (!clause.op && !clause.stars)
        return clause.negated ? [text($localize`that have a rating`)] : [text($localize`that have no rating`)];
    const stars = term(
        clause.stars === 1 ? $localize`1 star` : $localize`${clause.stars}:count: stars`,
        'size',
        clause.negated,
        clause.token,
    );
    return [...not(clause.negated), ...phrase(RATING_PHRASES[clause.op](), { stars })];
}

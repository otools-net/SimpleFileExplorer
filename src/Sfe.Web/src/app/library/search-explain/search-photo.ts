import { not, phrase, Segment, slot, term, text } from './search-segments';

/*
 * The details read from photos and videos in a search (`taken:`, `camera:`, `iso:`, `gps:`), parsed as
 * PhotoFilter.TryParse and TakenPeriod.TryParse (Sfe.Core/Search/) read them, and put into words.
 */

const PREFIXES = ['taken:', 'camera:', 'iso:', 'gps:'];
const DATE_PATTERN = /^([0-9]{4})(?:-([0-9]{1,2})(?:-([0-9]{1,2}))?)?$/;
const ISO_PATTERN = /^(<=|>=|<|>|=)?([0-9]{1,9})$/;

/** A date as typed: its label, its start and the start of the period after it (as numbers to compare). */
interface TypedDate {
    label: string;
    day: boolean;
    start: number;
    end: number;
}

export type PhotoClause =
    | { kind: 'taken'; op: string; date: TypedDate; until: TypedDate | null; token: string; negated: boolean }
    | { kind: 'camera'; value: string; token: string; negated: boolean }
    | { kind: 'iso'; op: string; iso: number; token: string; negated: boolean }
    | { kind: 'gps'; located: boolean; token: string; negated: boolean };

/** How a date taken compares, around the date typed (`date`); a day alone is "on" it, a month or a year "in" it. */
const TAKEN_PHRASES: Record<string, () => string> = {
    '<': () => $localize`taken before ${slot('date')}:date:`,
    '<=': () => $localize`taken by the end of ${slot('date')}:date:`,
    '>': () => $localize`taken after ${slot('date')}:date:`,
    '>=': () => $localize`taken from ${slot('date')}:date: onwards`,
    in: () => $localize`taken in ${slot('date')}:date:`,
    on: () => $localize`taken on ${slot('date')}:date:`,
};

/** How a sensitivity compares, around the number typed (`iso`). */
const ISO_PHRASES: Record<string, () => string> = {
    '<': () => $localize`taken at an ISO below ${slot('iso')}:iso:`,
    '<=': () => $localize`taken at an ISO of at most ${slot('iso')}:iso:`,
    '>': () => $localize`taken at an ISO above ${slot('iso')}:iso:`,
    '>=': () => $localize`taken at an ISO of at least ${slot('iso')}:iso:`,
    '': () => $localize`taken at ISO ${slot('iso')}:iso:`,
};

/**
 * The clause of a `taken:`, `camera:`, `iso:` or `gps:` term; `ignored` (with a note) when it is malformed, as the
 * server ignores it, never searched as a word; null for any other term.
 */
export function readPhoto(
    body: string,
    token: string,
    negated: boolean,
    notes: Segment[][],
): PhotoClause | 'ignored' | null {
    const lower = body.toLowerCase();
    const prefix = PREFIXES.find((p) => lower.startsWith(p));
    if (!prefix) return null;
    const value = body.slice(prefix.length);
    const clause = parsePhoto(prefix, value, token, negated);
    if (clause) return clause;
    notes.push(ignoredPhotoNote(token, negated));
    return 'ignored';
}

function parsePhoto(prefix: string, value: string, token: string, negated: boolean): PhotoClause | null {
    switch (prefix) {
        case 'taken:':
            return parseTaken(value, token, negated);
        case 'camera:': {
            const camera = value.replaceAll('"', '').trim();
            return camera ? { kind: 'camera', value: camera, token, negated } : null;
        }
        case 'iso:': {
            const match = ISO_PATTERN.exec(value);
            if (!match) return null;
            return { kind: 'iso', op: match[1] === '=' ? '' : (match[1] ?? ''), iso: Number(match[2]), token, negated };
        }
        default: {
            const located = value.toLowerCase();
            return located === 'yes' || located === 'no'
                ? { kind: 'gps', located: located === 'yes', token, negated }
                : null;
        }
    }
}

/** Like TakenPeriod.TryParse: a date with an operator, or two dates joined by `..`. */
function parseTaken(value: string, token: string, negated: boolean): PhotoClause | null {
    const range = value.indexOf('..');
    if (range >= 0) {
        const first = readDate(value.slice(0, range));
        const last = readDate(value.slice(range + 2));
        if (!first || !last || last.end <= first.start) return null;
        return { kind: 'taken', op: '', date: first, until: last, token, negated };
    }
    const match = /^(<=|>=|<|>|=)?(.*)$/s.exec(value);
    const date = readDate(match?.[2] ?? '');
    return date
        ? { kind: 'taken', op: match?.[1] === '=' ? '' : (match?.[1] ?? ''), date, until: null, token, negated }
        : null;
}

/** A year, a month or a day; null when it doesn't exist (and for 9999, which has no next year on the server). */
function readDate(typed: string): TypedDate | null {
    const match = DATE_PATTERN.exec(typed);
    if (!match) return null;
    const [year, month, day] = [Number(match[1]), Number(match[2] ?? 1), Number(match[3] ?? 1)];
    const start = utc(year, month - 1, day);
    const valid = new Date(start);
    if (year < 1 || year > 9998 || valid.getUTCMonth() !== month - 1 || valid.getUTCDate() !== day) return null;
    const end = match[3] ? utc(year, month - 1, day + 1) : match[2] ? utc(year, month, 1) : utc(year + 1, 0, 1);
    const format = match[3]
        ? { dateStyle: 'long' as const }
        : match[2]
          ? { year: 'numeric' as const, month: 'long' as const }
          : { year: 'numeric' as const };
    // UTC on both sides: the date typed is a day on the camera's clock, not a moment in the browser's zone.
    const label = new Intl.DateTimeFormat(undefined, { ...format, timeZone: 'UTC' }).format(valid);
    return { label, day: Boolean(match[3]), start, end };
}

/** A day in UTC, as milliseconds; months and days past their end roll over. Date.UTC would read 0–99 as 19xx. */
function utc(year: number, monthIndex: number, day: number): number {
    const date = new Date(0);
    date.setUTCFullYear(year, monthIndex, day);
    return date.getTime();
}

/** The note saying that a malformed photo details term is ignored, with terms that work. */
function ignoredPhotoNote(token: string, negated: boolean): Segment[] {
    return phrase(
        $localize`${slot('typed')}:typed: is ignored (try ${slot('a')}:a:, ${slot('b')}:b:, ${slot('c')}:c: \
or ${slot('d')}:d:).`,
        {
            typed: term(token, 'size', negated),
            a: term('taken:2024-07', 'size'),
            b: term('camera:"X100V"', 'text'),
            c: term('iso:>3200', 'size'),
            d: term('gps:yes', 'size'),
        },
    );
}

/** "taken in July 2024", "NOT taken with a camera called “X100V”", "with a location". */
export function photoPhrase(clause: PhotoClause): Segment[] {
    const value = (label: string) => term(label, 'size', clause.negated, clause.token);
    switch (clause.kind) {
        case 'taken': {
            if (clause.until)
                return [
                    ...not(clause.negated),
                    ...phrase($localize`taken from ${slot('from')}:from: to ${slot('to')}:to:`, {
                        from: value(clause.date.label),
                        to: value(clause.until.label),
                    }),
                ];
            const op = clause.op || (clause.date.day ? 'on' : 'in');
            return [...not(clause.negated), ...phrase(TAKEN_PHRASES[op](), { date: value(clause.date.label) })];
        }
        case 'camera':
            return [
                ...not(clause.negated),
                ...phrase($localize`taken with a camera whose make or model contains ${slot('camera')}:camera:`, {
                    camera: term(clause.value, 'text', clause.negated, clause.token),
                }),
            ];
        case 'iso':
            return [...not(clause.negated), ...phrase(ISO_PHRASES[clause.op](), { iso: value(String(clause.iso)) })];
        case 'gps':
            return clause.located !== clause.negated
                ? [text($localize`that say where they were taken`)]
                : [text($localize`that don't say where they were taken`)];
    }
}

/** The note on photo details terms: where the details come from, and what an excluded one finds. */
export function photoNotes(clauses: PhotoClause[]): Segment[][] {
    const notes: Segment[][] = [];
    if (clauses.length)
        notes.push([
            text($localize`The date taken, the camera, the ISO and the location come from the details that SFE reads \
in photos and videos. The date is the time that the camera's clock showed where the photo was taken.`),
        ]);
    if (clauses.some((clause) => clause.negated && clause.kind !== 'gps'))
        notes.push([
            text($localize`An excluded date taken, camera or ISO also finds the files that don't have one, such as \
documents, or photos whose details SFE hasn't read yet.`),
        ]);
    return notes;
}

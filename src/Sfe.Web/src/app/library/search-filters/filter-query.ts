import { termValue } from '../../tags/tags';

/*
 * The filter panel's fields, read from a search and written back into it in the query language (SearchQuery.cs):
 * the server's search is the same whether a term was typed or set in the panel. Only the forms the panel writes are
 * read into it; every other term (words, `e:`, a `-` before a term, a second size…) is kept as it was, in its place
 * before the panel's terms.
 */

/** The fields typed as text. */
type TextField =
    | 'takenFrom'
    | 'takenTo'
    | 'sizeMin'
    | 'sizeMax'
    | 'widthMin'
    | 'heightMin'
    | 'durationMin'
    | 'durationMax'
    | 'camera'
    | 'artist'
    | 'album'
    | 'genre'
    | 'year';

export type FileKind = 'image' | 'video' | 'audio' | 'other';
export type Choice = '' | 'yes' | 'no';

/** The panel's fields; '' (or empty) = not filtered on. Texts are kept as typed (`10mb`, `1:30:00`, `2024-07`). */
export interface SearchFilters {
    types: FileKind[];
    takenFrom: string;
    takenTo: string;
    sizeMin: string;
    sizeMax: string;
    level: '' | 'hr' | 'lr';
    widthMin: string;
    heightMin: string;
    durationMin: string;
    durationMax: string;
    tags: string[];
    /** `>=1` … `>=5`, or `none` (not rated). */
    rating: string;
    favourite: Choice;
    watched: Choice;
    camera: string;
    artist: string;
    album: string;
    genre: string;
    year: string;
}

/** A search read for the panel: its fields, the terms it leaves as they are, and whether it can be read at all. */
export interface FilteredQuery {
    filters: SearchFilters;
    rest: string[];
    /** False for a search with alternatives (`,`): the panel's terms would only go to the last one. */
    readable: boolean;
}

export const FILE_KINDS: FileKind[] = ['image', 'video', 'audio', 'other'];
export const RATINGS = ['>=1', '>=2', '>=3', '>=4', '>=5', 'none'];

const DATE = /^\d{4}(-\d{1,2}(-\d{1,2})?)?$/;
const SIZE = /^\d+(\.\d+)?(b|kb|mb|gb|tb)?$/i;
const PIXELS = /^\d{1,9}$/;
const DURATION = /^(\d{1,9}(\.\d+)?(s|m|h)?|\d{1,6}(:\d{1,2}){1,2})$/i;
const YEAR = /^((<=|>=|<|>|=)?\d{4}|\d{4}\.\.\d{4})$/;

/** The checks of the fields typed as text; a field failing its check is not written. */
const CHECKS: Partial<Record<TextField, RegExp>> = {
    takenFrom: DATE,
    takenTo: DATE,
    sizeMin: SIZE,
    sizeMax: SIZE,
    widthMin: PIXELS,
    heightMin: PIXELS,
    durationMin: DURATION,
    durationMax: DURATION,
    year: YEAR,
};

export function noFilters(): SearchFilters {
    return {
        types: [],
        takenFrom: '',
        takenTo: '',
        sizeMin: '',
        sizeMax: '',
        level: '',
        widthMin: '',
        heightMin: '',
        durationMin: '',
        durationMax: '',
        tags: [],
        rating: '',
        favourite: '',
        watched: '',
        camera: '',
        artist: '',
        album: '',
        genre: '',
        year: '',
    };
}

/** The fields typed that the query language can't take (they would be left out). */
export function invalidFields(filters: SearchFilters): TextField[] {
    return (Object.keys(CHECKS) as TextField[]).filter((field) => {
        const value = filters[field].trim();
        return value !== '' && !CHECKS[field]?.test(value);
    });
}

/** The terms of `query`, split on spaces outside double quotes (as SearchQuery.SplitOutsideQuotes). */
export function splitTerms(query: string, separator = ' '): string[] {
    const terms: string[] = [];
    let start = 0;
    let quoted = false;
    for (let i = 0; i <= query.length; i++) {
        if (i < query.length && query[i] === '"') quoted = !quoted;
        if (i < query.length && (quoted || query[i] !== separator)) continue;
        const term = query.slice(start, i).trim();
        if (term) terms.push(term);
        start = i + 1;
    }
    return terms;
}

/** Reads `query` into the panel's fields; what they don't hold stays in `rest`, in its order. */
export function readFilters(query: string): FilteredQuery {
    const filters = noFilters();
    if (splitTerms(query, ',').length > 1) return { filters, rest: [query.trim()], readable: false };
    const rest = splitTerms(query).filter((term) => !readTerm(term, filters));
    return { filters, rest, readable: true };
}

/** The search: the terms kept, then the panel's, in the panel's order. */
export function writeFilters(filters: SearchFilters, rest: string[]): string {
    return [...rest, ...filterTerms(filters)].join(' ');
}

/** The panel's fields as terms, the invalid ones left out. */
export function filterTerms(filters: SearchFilters): string[] {
    const invalid = new Set(invalidFields(filters));
    const field = (name: TextField) => (invalid.has(name) ? '' : filters[name].trim());
    const terms: string[] = filters.types.map((kind) => `type:${kind}`);
    terms.push(...takenTerms(field('takenFrom'), field('takenTo')));
    if (field('sizeMin')) terms.push(`s:>=${field('sizeMin')}`);
    if (field('sizeMax')) terms.push(`s:<=${field('sizeMax')}`);
    if (filters.level) terms.push(`r:${filters.level}`);
    if (field('widthMin')) terms.push(`w:>=${field('widthMin')}`);
    if (field('heightMin')) terms.push(`h:>=${field('heightMin')}`);
    if (field('durationMin')) terms.push(`d:>=${field('durationMin')}`);
    if (field('durationMax')) terms.push(`d:<=${field('durationMax')}`);
    terms.push(...filters.tags.map((tag) => `t:${termValue(tag)}`));
    if (filters.rating) terms.push(`rating:${filters.rating}`);
    if (filters.favourite) terms.push(`fav:${filters.favourite}`);
    if (filters.watched) terms.push(`watched:${filters.watched}`);
    for (const name of ['camera', 'artist', 'album', 'genre'] as const)
        if (field(name)) terms.push(`${name}:${termValue(field(name))}`);
    if (field('year')) terms.push(`year:${field('year')}`);
    return terms;
}

function takenTerms(from: string, to: string): string[] {
    if (from && to) return [from === to ? `taken:${from}` : `taken:${from}..${to}`];
    if (from) return [`taken:>=${from}`];
    return to ? [`taken:<=${to}`] : [];
}

/** Puts `term` into its field when it has one of the panel's forms and the field is still empty. */
function readTerm(term: string, filters: SearchFilters): boolean {
    const colon = term.indexOf(':');
    if (term.startsWith('-') || colon < 1) return false;
    const name = term.slice(0, colon).toLowerCase();
    const value = term.slice(colon + 1);
    const reader = READERS[name];
    return reader ? reader(value, filters) : false;
}

type Reader = (value: string, filters: SearchFilters) => boolean;

/** Sets a text field from `op` + value (`s:>=10mb`): only when the field is empty and the value valid. */
function compared(field: TextField, op: string, check: RegExp): Reader {
    return (value, filters) => {
        if (!value.startsWith(op) || filters[field] !== '' || !check.test(value.slice(op.length))) return false;
        filters[field] = value.slice(op.length);
        return true;
    };
}

function either(...readers: Reader[]): Reader {
    return (value, filters) => readers.some((read) => read(value, filters));
}

function text(field: 'camera' | 'artist' | 'album' | 'genre' | 'year', check?: RegExp): Reader {
    return (value, filters) => {
        const unquoted = value.replaceAll('"', '').trim();
        if (!unquoted || filters[field] !== '' || (check && !check.test(unquoted))) return false;
        filters[field] = unquoted;
        return true;
    };
}

function choice(field: 'favourite' | 'watched'): Reader {
    return (value, filters) => {
        const lower = value.toLowerCase();
        if ((lower !== 'yes' && lower !== 'no') || filters[field] !== '') return false;
        filters[field] = lower;
        return true;
    };
}

const readTag: Reader = (value, filters) => {
    const name = value.replaceAll('"', '').trim();
    if (!name) return false;
    filters.tags.push(name);
    return true;
};

const READERS: Record<string, Reader> = {
    type: (value, filters) => {
        const kind = value.toLowerCase() as FileKind;
        if (!FILE_KINDS.includes(kind) || filters.types.includes(kind)) return false;
        filters.types.push(kind);
        return true;
    },
    taken: readTaken,
    s: either(compared('sizeMin', '>=', SIZE), compared('sizeMax', '<=', SIZE)),
    r: (value, filters) => {
        const level = value.toLowerCase();
        if ((level !== 'hr' && level !== 'lr') || filters.level) return false;
        filters.level = level;
        return true;
    },
    w: compared('widthMin', '>=', PIXELS),
    h: compared('heightMin', '>=', PIXELS),
    d: either(compared('durationMin', '>=', DURATION), compared('durationMax', '<=', DURATION)),
    t: readTag,
    tag: readTag,
    rating: (value, filters) => {
        const rating = value.toLowerCase();
        if (!RATINGS.includes(rating) || filters.rating) return false;
        filters.rating = rating;
        return true;
    },
    fav: choice('favourite'),
    watched: choice('watched'),
    read: choice('watched'),
    camera: text('camera'),
    artist: text('artist'),
    album: text('album'),
    genre: text('genre'),
    year: text('year', YEAR),
};

/** The two ends of `taken:2024` (both), `taken:a..b`, `taken:>=a`, `taken:<=b`. */
function takenBounds(value: string): [string, string] {
    const range = /^(.+)\.\.(.+)$/.exec(value);
    if (range) return [range[1], range[2]];
    if (value.startsWith('>=')) return [value.slice(2), ''];
    if (value.startsWith('<=')) return ['', value.slice(2)];
    return [value, value];
}

function readTaken(value: string, filters: SearchFilters): boolean {
    if (filters.takenFrom || filters.takenTo) return false;
    const bounds = takenBounds(value);
    if (!bounds.every((bound) => bound === '' || DATE.test(bound))) return false;
    [filters.takenFrom, filters.takenTo] = bounds;
    return true;
}

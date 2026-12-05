import { normalize, searchWords } from '../../admin/admin-search';
import { parentPath } from '../../core/paths';

/** Fewest letters typed before the palette asks the index for folders. */
export const LOOKUP_MIN_LENGTH = 2;
/** Matches asked of the search: the folders are read from their paths. */
export const LOOKUP_MATCHES = 100;

/**
 * The search (`GET search`) finding files under folders whose path holds every word of `query`: `*` makes its words
 * match the whole path. Null when the query is too short, or holds the search's own syntax (a term, a quote, an
 * exclusion, a comma).
 */
export function lookupQuery(query: string): string | null {
    const words = query.trim().split(/\s+/).filter(Boolean);
    if (words.join('').length < LOOKUP_MIN_LENGTH || words.some((word) => /[:",*]|^-/.test(word))) return null;
    return `*${words.join(' ')}`;
}

/**
 * The folders that `paths` (files found) are in whose own path holds every word of `query`: for each file, the
 * highest such folder (the one whose name completes the match), in the order found, at most `limit`.
 */
export function foldersOf(paths: readonly string[], query: string, limit: number): string[] {
    const words = searchWords(query);
    const found = new Set<string>();
    for (const path of paths) {
        const folder = highestMatch(parentPath(path), words);
        if (folder !== null) found.add(folder);
        if (found.size >= limit) break;
    }
    return [...found];
}

function highestMatch(folder: string, words: readonly string[]): string | null {
    let match: string | null = null;
    for (let current = folder; current; current = parentPath(current)) {
        const text = normalize(current);
        if (!words.every((word) => text.includes(word))) break;
        match = current;
    }
    return match;
}

import { Api } from '../../core/api/api.service';
import { termAt } from '../../tags/tags';
import { SearchSuggestion } from './search-filters.models';

/*
 * The search box's suggestions for the word being typed (GET search/suggest). Loaded by `import()` on the first
 * keystroke: none of this is in the first download (agents/docs/development/bundle-size.md).
 */

/** The word around the caret: its bounds in the box, and what is typed of it up to the caret. */
export interface TypedWord {
    start: number;
    end: number;
    text: string;
}

/** A suggestion as the list shows it: with a hint that says what it is. */
export interface ShownSuggestion extends SearchSuggestion {
    hint: string;
}

/** What a term's name finds, shown beside it. */
const TERM_HINTS: Record<string, () => string> = {
    'tag:': () => $localize`Files with a tag, or with a tag that inherits from it`,
    'type:': () => $localize`Photos, videos, audio files or other files`,
    'e:': () => $localize`Files with an extension`,
    's:': () => $localize`Files by their size`,
    'd:': () => $localize`Videos and audio files by their duration`,
    'w:': () => $localize`Photos and videos by their width in pixels`,
    'h:': () => $localize`Photos and videos by their height in pixels`,
    'r:': () => $localize`Photos and videos by their resolution`,
    'fav:': () => $localize`Your favourites`,
    'rating:': () => $localize`Files by their rating`,
    'watched:': () => $localize`Videos that you have watched`,
    'read:': () => $localize`Books and comics that you have read`,
    'taken:': () => $localize`Photos and videos by the date that they were taken`,
    'camera:': () => $localize`Photos and videos by the camera that took them`,
    'iso:': () => $localize`Photos by their ISO`,
    'gps:': () => $localize`Photos and videos that say where they were taken`,
    'artist:': () => $localize`Audio files by their artist`,
    'album:': () => $localize`Audio files by their album`,
    'genre:': () => $localize`Audio files by their genre`,
    'year:': () => $localize`Audio files by the year of their release`,
    'health:': () => $localize`Files that the library health check found a problem with`,
    'special:untagged': () => $localize`Files without tags`,
};

/** The word around `caret` in `value`; null when nothing of it is typed before the caret. */
export function wordAt(value: string, caret: number): TypedWord | null {
    const { start, end } = termAt(value, caret);
    const text = value.slice(start, caret);
    return text.trim() ? { start, end, text } : null;
}

/** The suggestions for the word at `caret`, searching in `path`; null when no word is typed there. */
export async function suggest(
    api: Api,
    value: string,
    caret: number,
    path: string,
    signal: AbortSignal,
): Promise<{ word: TypedWord; items: ShownSuggestion[] } | null> {
    const word = wordAt(value, caret);
    if (!word) return null;
    const found = await api.searchSuggestions({ q: word.text, path }, signal);
    return { word, items: found.map((item) => ({ ...item, hint: hintOf(item) })) };
}

/**
 * `value` with `word` replaced by the suggestion, and where the caret goes. A term's name ends with its colon, so the
 * caret stays after it for the value; anything else is complete and gets a space after it at the end of the box.
 */
export function applySuggestion(
    value: string,
    word: TypedWord,
    suggestion: SearchSuggestion,
): { value: string; caret: number } {
    const complete = !suggestion.text.endsWith(':');
    const completed = suggestion.text + (complete && word.end === value.length ? ' ' : '');
    const caret = word.start + completed.length;
    return { value: value.slice(0, word.start) + completed + value.slice(word.end), caret };
}

function hintOf(item: SearchSuggestion): string {
    switch (item.kind) {
        case 'term':
            return TERM_HINTS[item.label.toLowerCase()]?.() ?? '';
        case 'tag':
            return $localize`:a suggestion of the search box:Tag`;
        case 'folder':
            return $localize`Opens this folder`;
        default:
            return item.text === item.label ? '' : item.text;
    }
}

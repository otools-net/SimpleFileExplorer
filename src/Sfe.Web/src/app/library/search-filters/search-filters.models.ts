/** What a suggestion of the search box completes (`GET search/suggest`, SearchSuggestion on the server). */
export type SuggestionKind = 'term' | 'value' | 'tag' | 'folder';

/** A suggestion for the word being typed: `text` replaces it; a folder is opened (`path`). */
export interface SearchSuggestion {
    kind: SuggestionKind;
    text: string;
    label: string;
    path?: string | null;
}

/** How many files of a search have one value, and the term that keeps only those (`type:image`, `e:jpg`). */
export interface FacetCount {
    value: string;
    term: string;
    count: number;
}

/** The files of a search counted by value (`GET search/facets`); nothing counted when `tooMany` or `timedOut`. */
export interface SearchFacets {
    total: number;
    tooMany: boolean;
    timedOut: boolean;
    kinds: FacetCount[];
    extensions: FacetCount[];
    years: FacetCount[];
    tags: FacetCount[];
}

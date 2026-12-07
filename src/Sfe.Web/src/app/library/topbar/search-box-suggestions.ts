import { signal } from '@angular/core';
import { Api } from '../../core/api/api.service';
import type { ShownSuggestion, TypedWord } from '../search-filters/search-suggest';

type SuggestModule = typeof import('../search-filters/search-suggest');

/**
 * The search box's suggestions for the word typed (term names and values, tags, folders), asked of the server. Their
 * code (`search-suggest.ts`) is loaded by `import()` on the first keystroke; a new request cancels the one before.
 */
export class SearchBoxSuggestions {
    readonly items = signal<ShownSuggestion[]>([]);
    /** The icon of each kind of suggestion in the list. */
    readonly icons = { term: 'search', value: 'check', tag: 'tag', folder: 'folder' };

    private loader: Promise<SuggestModule> | null = null;
    private module: SuggestModule | null = null;
    private abort: AbortController | null = null;
    /** The word the suggestions were made for. */
    private word: TypedWord | null = null;

    constructor(private readonly api: Api) {}

    /**
     * Asks for the suggestions of the word at the caret of `input`, searching in `path`; they are kept only while
     * `current()` (no newer request, the box still focused). False when none were asked or the answer came too late.
     */
    async load(input: HTMLInputElement, path: string, current: () => boolean): Promise<boolean> {
        const caret = input.selectionStart;
        this.abort?.abort();
        if (caret === null || caret !== input.selectionEnd) return false;
        const abort = (this.abort = new AbortController());
        let found;
        try {
            this.module = await (this.loader ??= import('../search-filters/search-suggest'));
            found = await this.module.suggest(this.api, input.value, caret, path, abort.signal);
        } catch {
            return false;
        }
        if (!current() || !found) return false;
        this.word = found.word;
        this.items.set(found.items);
        return true;
    }

    /** Puts `suggestion` in place of the word in `input`, the caret after it; false when that can't be done. */
    apply(input: HTMLInputElement, suggestion: ShownSuggestion): boolean {
        if (!this.word || !this.module) return false;
        const applied = this.module.applySuggestion(input.value, this.word, suggestion);
        input.value = applied.value;
        input.setSelectionRange(applied.caret, applied.caret);
        return true;
    }

    clear(): void {
        this.abort?.abort();
        this.items.set([]);
    }
}

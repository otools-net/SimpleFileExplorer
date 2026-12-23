import {
    ChangeDetectionStrategy,
    Component,
    computed,
    effect,
    ElementRef,
    inject,
    signal,
    untracked,
    viewChild,
} from '@angular/core';
import { Api } from '../../core/api/api.service';
import { icu } from '../../core/i18n/icu';
import { TagDetails } from '../../core/models/tag.models';
import { ContextMenu, ContextMenuDirective, MenuTarget } from '../../menus/context-menu';
import { IconComponent } from '../../shared/icon.component';
import { TagChipComponent } from '../../tags/tag-chip.component';
import { describeTag, TagTerm, tagTermAt, termValue } from '../../tags/tags';
import { routeParams } from '../library-route';
import { ListingStore } from '../listing.store';
import { SearchBoxState } from '../search-explain/search-box-state';
import { matchedParts, SearchHistory } from '../search-history.service';
import { SearchHelpDialog } from './search-help.dialog';
import { SearchFiltersDialog } from '../search-filters/search-filters.dialog';
import { Dialogs } from '../dialogs.service';
import { ConfigService } from '../../core/config.service';
import { canSaveSearch, saveSearch } from '../quick-links/save-search';
import { historyEntryTarget } from './search-history-menu';
import { scopeText, scopeTitle } from './search-scope';
import { SearchScopeMenu } from './search-scope-menu';
import type { ShownSuggestion } from '../search-filters/search-suggest';
import { SearchBoxSuggestions } from './search-box-suggestions';
import { filtersIn, searchOptionsTarget } from './search-options';

const LIVE_SEARCH_MIN_LENGTH = 4; // search as you type once the query is longer than 3 characters
const LIVE_SEARCH_DELAY = 300; // ms of typing pause before the search runs
const LIST_ID = 'search-suggestions';

/**
 * The search box: searches as you type (after a pause, once the query is long enough), in the folder browsed.
 * While a `t:` term is typed it suggests tags; a half-typed tag name matches nothing, so the live search waits until
 * a tag is picked or the caret leaves the term. Elsewhere it suggests what completes the word (`SearchBoxSuggestions`),
 * then the searches made before (`SearchHistory`), those starting with the text first; a search is kept when
 * submitted, picked, or when the box is left on its results. One options button holds the filter panel (deferred),
 * the explanation, the saving in the quick links and the syntax help: the box keeps only the count and the scope.
 */
@Component({
    selector: 'form[sfeSearchBox]',
    imports: [IconComponent, SearchHelpDialog, SearchFiltersDialog, TagChipComponent, ContextMenuDirective],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'search', role: 'search', autocomplete: 'off', '(submit)': 'submit($event)' },
    templateUrl: './search-box.component.html',
})
export class SearchBoxComponent {
    private readonly store = inject(ListingStore);
    protected readonly search = inject(SearchBoxState);
    private readonly api = inject(Api);
    private readonly history = inject(SearchHistory);
    private readonly scopeMenu = inject(SearchScopeMenu);
    private readonly menu = inject(ContextMenu);
    private readonly dialogs = inject(Dialogs);
    private readonly config = inject(ConfigService);

    private readonly input = viewChild.required<ElementRef<HTMLInputElement>>('input');

    protected readonly listId = LIST_ID;
    protected readonly options = signal<TagDetails[]>([]);
    /** What completes the word typed (not in a tag term), listed before the searches made before. */
    protected readonly server = new SearchBoxSuggestions(this.api);
    protected readonly suggestions = this.server.items;
    /** Searches made before, suggested while no tag term is typed. */
    protected readonly recent = signal<string[]>([]);
    /** The text the searches were suggested for, shown in bold in them. */
    private readonly recentFor = signal('');
    protected readonly active = signal(-1);
    protected readonly suggesting = signal(false);
    protected readonly emptyText = signal('');
    protected readonly describe = describeTag;
    protected readonly suggestionsLabel = $localize`Suggestions and recent searches`;
    protected readonly tagsLabel = $localize`Tags`;

    private liveSearchTimer = 0;
    private suggestTimer = 0;
    private sequence = 0;

    /** The id of the suggestion picked with the arrows, for the screen readers; null when none is. */
    protected readonly activeId = computed(() =>
        this.suggesting() && this.active() >= 0 ? `${this.listId}-${this.active()}` : null,
    );

    protected readonly scopeText = computed(() => scopeText(this.store.route(), this.scopeMenu.scopes()));
    protected readonly scopeTitle = computed(() => scopeTitle(this.store.route(), this.scopeMenu.scopes()));
    /** How many files the search found, once its results are listed and only while the box still holds its query. */
    protected readonly found = computed(() => {
        const q = this.store.route().q;
        if (!q || this.store.everywhere() || this.store.status() !== 'ready' || this.search.text().trim() !== q)
            return null;
        const total = this.store.total();
        const count = total?.count ?? this.store.items().length;
        const more = total ? total.capped : this.store.hasMore();
        return {
            text: `${count.toLocaleString()}${more ? '+' : ''}`,
            title: more
                ? icu($localize`{count, plural, one {# file or more found} other {# files or more found}}.`, { count })
                : icu($localize`{count, plural, one {# file found} other {# files found}}.`, { count }),
        };
    });

    /** How many filters of the panel the search shown holds: a count on the options button. */
    protected readonly filters = computed(() => filtersIn(this.store.route().q));

    constructor() {
        // While typing, keep the box as is (e.g. a trailing space) when it already matches the route.
        effect(() => {
            const q = this.store.route().q;
            untracked(() => {
                const input = this.input().nativeElement;
                if (document.activeElement !== input || input.value.trim() !== q) input.value = q;
                this.search.text.set(input.value);
            });
        });
    }

    protected parts(query: string) {
        return matchedParts(query, this.recentFor());
    }

    focus(): void {
        const input = this.input().nativeElement;
        input.focus();
        input.select();
    }

    /** The options of the search (search-options.ts): the filters, the explanation, saving it, the syntax. */
    protected openOptions(button: HTMLElement): void {
        const route = () => this.store.route();
        const options = () => ({
            filters: this.filters(),
            canExplain: this.search.canExplain(),
            explainOpen: this.search.explainOpen(),
            // While the box still holds the search shown.
            canSave: canSaveSearch(route(), this.config, this.dialogs) && this.search.text().trim() === route().q,
            openFilters: () => this.dialogs.searchFilters()?.open(),
            setExplainOpen: (open: boolean) => this.search.setExplainOpen(open),
            save: () => void saveSearch(route(), this.dialogs),
            openHelp: () => this.dialogs.searchHelp()?.open(),
        });
        this.menu.toggle(searchOptionsTarget(options), button);
    }

    /** Adds `term` (an example of the syntax help) at the end of the box and searches as if it had been typed. */
    protected addTerm(term: string): void {
        const input = this.input().nativeElement;
        const text = input.value.trimEnd();
        input.value = text ? `${text} ${term}` : term;
        input.focus();
        input.setSelectionRange(input.value.length, input.value.length);
        this.onInput();
    }

    protected submit(event: Event): void {
        event.preventDefault();
        clearTimeout(this.liveSearchTimer);
        const input = this.input().nativeElement;
        input.blur();
        this.searchFor(input.value.trim());
        this.history.record(input.value);
    }

    protected onInput(): void {
        this.search.text.set(this.input().nativeElement.value);
        clearTimeout(this.liveSearchTimer);
        this.liveSearchTimer = setTimeout(() => {
            if (!this.tagTerm()) this.liveSearch();
        }, LIVE_SEARCH_DELAY);
        clearTimeout(this.suggestTimer);
        this.suggestTimer = setTimeout(() => this.updateSuggestions(), 120);
    }

    /** The native clear button ("x") empties the box: go back to browsing. */
    protected onClear(): void {
        if (!this.input().nativeElement.value && this.store.route().q) this.store.navigate({ q: '' });
    }

    /** While searching: the menu of where to search (this folder, the whole location, everywhere). */
    protected onScope(button: HTMLElement): void {
        if (!this.store.route().q) {
            this.input().nativeElement.focus();
            return;
        }
        this.menu.toggle(this.scopeMenu.target(), button);
    }

    protected async updateSuggestions(): Promise<void> {
        const term = this.tagTerm();
        const request = ++this.sequence;
        if (!term) {
            this.showRecent();
            void this.loadSuggestions(request);
            return;
        }
        this.recent.set([]);
        let results;
        try {
            results = await this.api.tags({ q: term.text, limit: 12 });
        } catch {
            this.hideSuggestions();
            return;
        }
        if (request !== this.sequence || document.activeElement !== this.input().nativeElement) return;
        const options = [...results.matches, ...results.descendants].slice(0, 12);
        this.options.set(options);
        this.active.set(options.length ? 0 : -1);
        this.emptyText.set(term.text ? $localize`No tag matches “${term.text}:text:”.` : $localize`No tags yet.`);
        this.suggesting.set(true);
    }

    /** The server's suggestions for the word typed; not in a connection's files (they come from the library). */
    private async loadSuggestions(request: number): Promise<void> {
        const input = this.input().nativeElement;
        if (this.store.route().c != null) return;
        const current = () => request === this.sequence && document.activeElement === input;
        if (!(await this.server.load(input, this.store.route().path, current))) return;
        this.active.set(-1);
        this.suggesting.set(this.suggestions().length > 0 || this.recent().length > 0);
    }

    /** Completes the word typed (a term's name, then its values are suggested; else searched), or opens a folder. */
    protected pickSuggestion(suggestion: ShownSuggestion): void {
        const input = this.input().nativeElement;
        this.hideSuggestions();
        if (suggestion.kind === 'folder') {
            input.value = '';
            this.search.text.set('');
            input.blur();
            this.store.navigate({ path: suggestion.path ?? '', q: '' });
            return;
        }
        if (!this.server.apply(input, suggestion)) return;
        this.search.text.set(input.value);
        clearTimeout(this.liveSearchTimer);
        if (suggestion.text.endsWith(':')) void this.updateSuggestions();
        else this.liveSearch(true);
    }

    /** Leaving the box on the results of what it holds (searched as typed) keeps that search. */
    protected onBlur(): void {
        this.hideSuggestions();
        const q = this.store.route().q;
        if (q && q === this.input().nativeElement.value.trim()) this.history.record(q);
    }

    protected pickRecent(query: string): void {
        const input = this.input().nativeElement;
        input.value = query;
        this.search.text.set(query);
        clearTimeout(this.liveSearchTimer);
        clearTimeout(this.suggestTimer);
        input.blur();
        this.searchFor(query);
        this.history.record(query);
    }

    /** The menu of a search of the history: search it again (here, or in a new tab), or forget it. */
    protected recentTarget(query: string): MenuTarget {
        return historyEntryTarget(query, {
            search: () => this.pickRecent(query),
            href: () => this.store.pageUrl(routeParams({ ...this.store.route(), q: query })),
            remove: () => this.history.remove(query),
        });
    }

    protected removeRecent(event: Event, query: string): void {
        event.stopPropagation();
        this.history.remove(query);
        this.showRecent();
    }

    protected pick(tag: TagDetails): void {
        const term = this.tagTerm();
        if (!term) return;
        const input = this.input().nativeElement;
        const value = input.value;
        const completed = term.negation + term.prefix + termValue(tag.name) + (term.end === value.length ? ' ' : '');
        input.value = value.slice(0, term.start) + completed + value.slice(term.end);
        const caret = term.start + completed.length;
        input.setSelectionRange(caret, caret);
        this.search.text.set(input.value);
        this.hideSuggestions();
        clearTimeout(this.liveSearchTimer);
        this.liveSearch(true);
    }

    /** Moving the caret into or out of a tag term. */
    protected onKeyup(event: KeyboardEvent): void {
        if (['ArrowLeft', 'ArrowRight', 'Home', 'End'].includes(event.key)) void this.updateSuggestions();
    }

    protected onKeydown(event: KeyboardEvent): void {
        if (!this.suggesting()) return;
        if (this.recent().length || this.suggestions().length) {
            this.onListKeydown(event);
            return;
        }
        const options = this.options();
        if ((event.key === 'ArrowDown' || event.key === 'ArrowUp') && options.length) {
            event.preventDefault();
            this.active.update(
                (active) => (active + (event.key === 'ArrowDown' ? 1 : -1) + options.length) % options.length,
            );
            this.scrollActiveIntoView();
        } else if ((event.key === 'Enter' || event.key === 'Tab') && this.active() >= 0) {
            // Complete the term instead of submitting the search or leaving the box.
            event.preventDefault();
            this.pick(options[this.active()]);
        } else if (event.key === 'Escape') {
            // Close the suggestions; a search box would also clear itself on Escape.
            event.preventDefault();
            this.hideSuggestions();
        }
    }

    /**
     * Lists the results of `q`, unless they are listed already: Enter after a live search (or a phone keyboard's
     * search key, to close the keyboard) would load them again and lose the scroll position.
     */
    private searchFor(q: string): void {
        if (q !== this.store.route().q || this.store.status() === 'error') this.store.navigate({ q });
    }

    /** `complete`: the query is not still being typed, search it whatever its length. */
    private liveSearch(complete = false): void {
        const q = this.input().nativeElement.value.trim();
        const route = this.store.route();
        if (q === route.q || (q && q.length < LIVE_SEARCH_MIN_LENGTH && !complete)) return;
        // The first keystroke search gets its own history entry; refinements replace it.
        this.store.navigate({ q }, { replace: Boolean(route.q) });
    }

    /** The tag term (`t:`, `tag:`, `-t:`...) around the caret, if any. */
    private tagTerm(): TagTerm | null {
        const input = this.input().nativeElement;
        if (input.selectionStart !== input.selectionEnd || input.selectionStart === null) return null;
        return tagTermAt(input.value, input.selectionStart);
    }

    private hideSuggestions(): void {
        this.sequence++;
        this.server.clear();
        this.options.set([]);
        this.recent.set([]);
        this.active.set(-1);
        this.suggesting.set(false);
    }

    /** None is highlighted at first, so Enter still searches what was typed. */
    private showRecent(): void {
        const input = this.input().nativeElement;
        const recent = document.activeElement === input ? this.history.suggest(input.value) : [];
        this.options.set([]);
        this.server.clear();
        this.recent.set(recent);
        this.recentFor.set(input.value);
        this.active.set(-1);
        this.suggesting.set(recent.length > 0);
    }

    /**
     * The suggestions, then the searches made before: the arrows go round them and back to none (-1); Enter takes the
     * highlighted one, else searches the box; Tab completes the word with the highlighted suggestion, or the first.
     */
    private onListKeydown(event: KeyboardEvent): void {
        const suggestions = this.suggestions();
        const recent = this.recent();
        const active = this.active();
        if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
            event.preventDefault();
            const count = suggestions.length + recent.length + 1;
            this.active.set(((active + 1 + (event.key === 'ArrowDown' ? 1 : -1) + count) % count) - 1);
            this.scrollActiveIntoView();
        } else if (event.key === 'Enter' && active >= 0) {
            event.preventDefault();
            if (active < suggestions.length) this.pickSuggestion(suggestions[active]);
            else this.pickRecent(recent[active - suggestions.length]);
        } else if (event.key === 'Tab' && !event.shiftKey && suggestions.length) {
            event.preventDefault();
            this.pickSuggestion(suggestions[active >= 0 && active < suggestions.length ? active : 0]);
        } else if (event.key === 'Escape') {
            event.preventDefault();
            this.hideSuggestions();
        }
    }

    private scrollActiveIntoView(): void {
        queueMicrotask(() =>
            document.getElementById(`${LIST_ID}-${this.active()}`)?.scrollIntoView({ block: 'nearest' }),
        );
    }
}

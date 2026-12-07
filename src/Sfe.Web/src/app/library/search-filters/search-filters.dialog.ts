import { ChangeDetectionStrategy, Component, computed, inject, signal, viewChild } from '@angular/core';
import { Api, ApiError } from '../../core/api/api.service';
import { icu } from '../../core/i18n/icu';
import { IconComponent } from '../../shared/icon.component';
import { SheetComponent } from '../../shared/sheet.component';
import { Dialogs, registerDialog } from '../dialogs.service';
import { ListingStore } from '../listing.store';
import { SearchBoxState } from '../search-explain/search-box-state';
import {
    Choice,
    FILE_KINDS,
    FileKind,
    invalidFields,
    noFilters,
    RATINGS,
    readFilters,
    SearchFilters,
    writeFilters,
} from './filter-query';
import { FacetCount, SearchFacets } from './search-filters.models';

/** The most files whose values the server counts (`SearchFacetService.DefaultMaxFiles`). */
const FACET_LIMIT = 10_000;

type TextField = Exclude<keyof SearchFilters, 'types' | 'tags' | 'level' | 'favourite' | 'watched'>;

/**
 * The search box's filter panel: fields for the type, the date taken, the size, the resolution, the duration, the
 * tags, the rating, favourites, watched, the camera and the music, written into the search in the query language
 * (`filter-query.ts`) and read back from it when it opens. "Show counts" counts the files that the search finds by
 * value (`GET search/facets`). A side panel on wide screens, a sheet on phones; deferred in the search box.
 */
@Component({
    selector: 'sfe-search-filters',
    imports: [SheetComponent, IconComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    templateUrl: './search-filters.dialog.html',
})
export class SearchFiltersDialog {
    private readonly api = inject(Api);
    private readonly store = inject(ListingStore);
    private readonly box = inject(SearchBoxState);
    private readonly dialogs = inject(Dialogs);
    private readonly sheet = viewChild.required<SheetComponent>('sheet');

    protected readonly kinds = FILE_KINDS;
    protected readonly ratings = RATINGS;
    protected readonly filters = signal<SearchFilters>(noFilters());
    /** The terms of the search that the panel doesn't hold, kept before its own. */
    private readonly rest = signal<string[]>([]);
    protected readonly readable = signal(true);
    protected readonly tagText = signal('');
    protected readonly counts = signal<SearchFacets | null>(null);
    protected readonly counting = signal(false);
    protected readonly kindsTitle = $localize`:counts of a search:Types`;
    protected readonly extensionsTitle = $localize`:counts of a search:Extensions`;
    protected readonly yearsTitle = $localize`:counts of a search:Years taken`;
    protected readonly tagsTitle = $localize`:counts of a search:Tags`;
    protected readonly narrowTitle = $localize`Keep only these files in the search.`;
    protected readonly countError = signal('');

    /** The search that the panel would run. */
    protected readonly query = computed(() => writeFilters(this.filters(), this.rest()));
    protected readonly invalid = computed(() => new Set<string>(invalidFields(this.filters())));
    protected readonly countSummary = computed(() => countSummary(this.counts()));

    constructor() {
        registerDialog((dialogs) => dialogs.searchFilters, this);
    }

    /** Opens the panel on the search that the box holds. */
    open(): void {
        this.read(this.box.text());
        this.counts.set(null);
        this.countError.set('');
        this.sheet().open();
    }

    protected kindLabel(kind: string): string {
        return KIND_LABELS[kind as FileKind]?.() ?? kind;
    }

    /** A count's value as the panel names it: the kinds in words, the rest as found. */
    protected countLabel(group: FacetCount[], found: SearchFacets, count: FacetCount): string {
        return group === found.kinds ? this.kindLabel(count.value) : count.value;
    }

    protected ratingLabel(rating: string): string {
        return rating === 'none'
            ? $localize`Not rated`
            : icu($localize`{count, plural, one {At least # star} other {At least # stars}}`, {
                  count: Number(rating.slice(2)),
              });
    }

    protected setText(field: TextField, value: string): void {
        this.filters.update((filters) => ({ ...filters, [field]: value }));
    }

    protected setLevel(value: string): void {
        this.filters.update((filters) => ({ ...filters, level: value === 'hr' || value === 'lr' ? value : '' }));
    }

    protected setChoice(field: 'favourite' | 'watched', value: string): void {
        const choice: Choice = value === 'yes' || value === 'no' ? value : '';
        this.filters.update((filters) => ({ ...filters, [field]: choice }));
    }

    protected toggleKind(kind: FileKind, on: boolean): void {
        this.filters.update((filters) => ({
            ...filters,
            types: on ? [...filters.types.filter((k) => k !== kind), kind] : filters.types.filter((k) => k !== kind),
        }));
    }

    /** Adds the tag typed (Enter or the Add button); a tag already there isn't added twice. */
    protected addTag(event?: Event): void {
        event?.preventDefault();
        const name = this.tagText().replaceAll('"', '').trim();
        if (!name) return;
        this.filters.update((filters) =>
            filters.tags.some((tag) => tag.toLowerCase() === name.toLowerCase())
                ? filters
                : { ...filters, tags: [...filters.tags, name] },
        );
        this.tagText.set('');
    }

    protected removeTag(name: string): void {
        this.filters.update((filters) => ({ ...filters, tags: filters.tags.filter((tag) => tag !== name) }));
    }

    /** Empties the panel's fields; the other terms of the search stay. */
    protected clear(): void {
        this.filters.set(noFilters());
        this.counts.set(null);
    }

    /** The syntax help, over the panel (its button in the search box is hidden on phones). */
    protected openSyntax(): void {
        this.dialogs.searchHelp()?.open();
    }

    /** Searches with the filters, and closes the panel. */
    protected apply(): void {
        this.search(this.query());
        this.sheet().close();
    }

    /** Counts the files that the search of the panel finds, by value. */
    protected async showCounts(): Promise<void> {
        this.counting.set(true);
        this.countError.set('');
        try {
            this.counts.set(await this.api.searchFacets({ q: this.query(), path: this.store.route().path }));
        } catch (error) {
            this.counts.set(null);
            const reason = error instanceof ApiError ? error.message : String(error);
            this.countError.set($localize`Could not count the files: ${reason}:reason:`);
        } finally {
            this.counting.set(false);
        }
    }

    /** Keeps only the files of a count: its term is added, the search runs, and the files are counted again. */
    protected async narrow(count: FacetCount): Promise<void> {
        this.read(`${this.query()} ${count.term}`.trim());
        this.search(this.query());
        await this.showCounts();
    }

    private read(query: string): void {
        const read = readFilters(query);
        this.filters.set(read.filters);
        this.rest.set(read.rest);
        this.readable.set(read.readable);
        this.tagText.set('');
    }

    private search(q: string): void {
        this.box.text.set(q);
        this.store.navigate({ q });
    }
}

const KIND_LABELS: Record<FileKind, () => string> = {
    image: () => $localize`:type of files:Photos`,
    video: () => $localize`:type of files:Videos`,
    audio: () => $localize`:type of files:Audio files`,
    other: () => $localize`:type of files:Other files`,
};

/** What the counts say about the files found, or why nothing was counted. */
function countSummary(counts: SearchFacets | null): string {
    if (!counts) return '';
    if (counts.tooMany)
        return $localize`The search finds more than ${FACET_LIMIT.toLocaleString()}:limit: files, so SFE doesn't count \
them. Add a filter to find fewer files.`;
    if (counts.timedOut)
        return $localize`Counting the files took too long, so SFE stopped. Add a filter to find fewer files.`;
    return icu($localize`{count, plural, one {The search finds # file.} other {The search finds # files.}}`, {
        count: counts.total,
    });
}

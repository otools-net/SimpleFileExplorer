import { computed, signal } from '@angular/core';
import { CHUNK, expandAll, filterTree, JsonDocument, JsonRow, parseJson, rowsOf } from './json-tree';

/** What opens at once: a small file whole, a large one as far as this many rows. */
const OPEN_ROWS = 500;
/** How long typing pauses before the filter takes what is typed in it. */
const FILTER_DELAY_MS = 200;

/**
 * The tree of a JSON file as `JsonViewComponent` shows it: the document as last parsed, the members open, the
 * "show more" pages taken, the filter and the member selected, and the rows they make.
 */
export class JsonOutline {
    /** The document as last parsed (as loaded, or as typed). */
    readonly document = signal<JsonDocument | null>(null);
    readonly query = signal('');
    readonly filtered = signal<ReturnType<typeof filterTree> | null>(null);
    readonly selected = signal<string | null>(null);
    private readonly expanded = signal<ReadonlySet<string>>(new Set());
    private readonly shown = signal<ReadonlyMap<string, number>>(new Map());
    private filterLater: ReturnType<typeof setTimeout> | undefined;

    readonly problems = computed(() => this.document()?.problems ?? []);
    readonly rows = computed(() => {
        const document = this.document();
        return document
            ? rowsOf(document.root, {
                  expanded: this.expanded(),
                  shown: this.shown(),
                  keep: this.filtered()?.keep ?? null,
              })
            : [];
    });
    readonly selectedRow = computed(() => {
        const id = this.selected();
        return id === null ? null : (this.rows().find((row) => row.id === id && !row.more) ?? null);
    });

    /** Parses `text`; the first time, opens as much as shows at once. The filter, when there is one, runs again. */
    parse(text: string, first: boolean): void {
        const document = parseJson(text);
        this.document.set(document);
        if (first) {
            const open = expandAll(document.root, OPEN_ROWS);
            if (document.root) open.add('');
            this.expanded.set(open);
            this.selected.set(document.root ? '' : null);
        }
        if (this.query().trim()) this.filtered.set(filterTree(document.root, this.query()));
    }

    setOpen(row: JsonRow, open: boolean): void {
        this.expanded.update((expanded) => {
            const next = new Set(expanded);
            if (open) next.add(row.id);
            else next.delete(row.id);
            return next;
        });
    }

    /** The next members of the container of the "show more" `row`. */
    showMore(row: JsonRow): void {
        const id = row.id.slice(0, -'#more'.length);
        this.shown.update((shown) => new Map(shown).set(id, (row.more?.shown ?? CHUNK) + CHUNK));
    }

    /** Opens everything under the member selected (the whole tree from the root), as far as a few thousand rows. */
    openAll(): void {
        const document = this.document();
        if (!document) return;
        const from = this.selectedRow()?.container ? (this.selected() ?? '') : '';
        const open = expandAll(document.root, undefined, from);
        this.expanded.update((expanded) => new Set([...expanded, ...open]));
    }

    closeAll(): void {
        this.expanded.set(new Set(['']));
        this.shown.set(new Map());
        this.selected.set(this.document()?.root ? '' : null);
    }

    /** Filters the tree on `query` once typing pauses. */
    setQuery(query: string): void {
        this.query.set(query);
        clearTimeout(this.filterLater);
        this.filterLater = setTimeout(() => {
            const document = this.document();
            this.filtered.set(query.trim() && document ? filterTree(document.root, query) : null);
        }, FILTER_DELAY_MS);
    }

    /** The view is gone: no filter runs any more. */
    dispose(): void {
        clearTimeout(this.filterLater);
    }
}

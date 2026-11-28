import { LocationStrategy } from '@angular/common';
import { afterNextRender, computed, inject, Injectable, Injector, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Api, ApiError } from '../core/api.service';
import { ConfigService, markSaved } from '../core/config.service';
import { Rights } from '../core/rights';
import { isViewable } from '../formats/formats';
import { LibraryItem } from '../core/models';
import { FileTags, TagDetails, TagScope, TagSummary } from '../core/tag.models';
import { FolderSiblings, ListingPage } from './library.models';
import { baseName, parentPath, pathDepth } from '../core/paths';
import { readPreference, writePreference } from '../core/preferences';
import { ToastService } from '../core/toast.service';
import { restorePosition } from './items/listing-position';
import { Dialogs } from './dialogs.service';
import { SidebarService } from './sidebar/sidebar.service';
import { currentSort, LibraryRoute, RestoreState, routeParams } from './library-route';
import { connectionPage, enterPlace, searchPage } from './connection-pages';

export type View = 'grid' | 'list' | 'single';
export const VIEWS: readonly View[] = ['grid', 'list', 'single'];
const VIEW_KEY = 'sfe.view';
/** A file shown by `reveal` is looked for among this many items of its folder at most (pages are loaded until then). */
export const REVEAL_LIMIT = 2000;
/** How long (ms) a revealed file stays highlighted. */
const REVEAL_HIGHLIGHT = 2500;

/**
 * The listing page's state: the route (folder or search), the items loaded so far page by page, the folders around
 * the browsed one, and the files selected for tagging. Components render it; navigation goes through `navigate`.
 */
@Injectable({ providedIn: 'root' })
export class ListingStore {
    private readonly api = inject(Api);
    private readonly config = inject(ConfigService);
    private readonly router = inject(Router);
    private readonly locations = inject(LocationStrategy);
    private readonly toasts = inject(ToastService);
    private readonly sidebar = inject(SidebarService);
    private readonly injector = inject(Injector);
    private readonly dialogs = inject(Dialogs);

    readonly route = signal<LibraryRoute>({ path: '', q: '', sort: '', desc: false });
    readonly view = signal<View>(readView());
    readonly items = signal<LibraryItem[]>([]);
    /** The last browse or search page received. */
    readonly listing = signal<ListingPage | null>(null);
    /** The folders before and after the one browsed, see `loadSiblings`. */
    readonly siblings = signal<FolderSiblings | null>(null);
    readonly hasMore = signal(false);
    /** Number of items of the folder, or of the search's matches (`capped`: at least that many); null when unknown. */
    readonly total = signal<{ count: number; capped: boolean } | null>(null);
    readonly status = signal<'loading' | 'ready' | 'error'>('loading');
    readonly error = signal<ApiError | null>(null);
    /** Bumped on navigation so stale responses are dropped; components reset their per-listing state on it. */
    readonly generation = signal(0);
    /** Paths of the selected files and folders (tagged, renamed... together); cleared on navigation. */
    readonly selection = signal<ReadonlySet<string>>(new Set());
    /** The file `reveal` just showed, highlighted for a moment. */
    readonly revealed = signal<string | null>(null);

    /** The loaded files that have a viewer (media, text...), in order: what the viewer steps through. */
    readonly viewable = computed(() => this.items().filter(isViewable));
    readonly folders = computed(() => this.items().filter((item) => item.kind === 'directory'));
    /** The loaded files (not folders), in listing order. */
    readonly files = computed(() => this.items().filter((item) => item.kind !== 'directory'));
    readonly searching = computed(() => Boolean(this.route().q));
    /** The search runs in every location the session uses, each apart (`EverywhereComponent`), not in the listing. */
    readonly everywhere = computed(() => Boolean(this.route().q && this.route().all));
    readonly sort = computed(() => currentSort(this.route()));
    /** What folder rules let the session do in the folder listed; null when none apply to it, and for searches. */
    readonly folderAccess = computed(() => {
        const page = this.listing();
        return page && 'directoryCount' in page ? (page.access ?? null) : null;
    });

    /**
     * The session may use `right` in the folder listed, or on `item` of it: a right of the space that the folder rules
     * let through there. The server checks again: this only hides what would be refused.
     */
    can(right: string, item?: LibraryItem | null): boolean {
        if (!this.config.can(right)) return false;
        const access = this.folderAccess();
        if (!access) return true;
        const children = access.children ?? {};
        const own = item
            ? (children[item.name] ??
              Object.entries(children).find(([name]) => name.toLowerCase() === item.name.toLowerCase())?.[1])
            : undefined;
        return (own ?? access).rights.includes(right);
    }

    /**
     * Where the session's library starts when folder rules let it reach one folder only, deep down (the server's
     * `access.start`): every folder it sees is there or below. Kept through searches; '' for the top.
     */
    readonly start = signal('');

    /** `path`, a library folder, is above `start`: the session only passes through it, never stays there. */
    passesThrough(path: string): boolean {
        return !this.route().c && pathDepth(path) < pathDepth(this.start());
    }

    /** Path of the file last (de)selected: shift-click extends from it. */
    private anchor: string | null = null;
    private loading: Promise<boolean> | null = null;
    /** Loaded items deleted since the last page came: the server's next page starts that much earlier. */
    private removedLoaded = 0;
    /** The current listing's requests: navigating cancels them, on the server too. */
    private requests = new AbortController();

    /** The file to show once its folder is listed, see `reveal`. */
    private revealing: string | null = null;
    private revealTimer = 0;

    /** Cancelled when the listing changes. */
    get signal(): AbortSignal {
        return this.requests.signal;
    }

    navigate(changes: Partial<LibraryRoute>, { replace = false } = {}): void {
        const route = { ...this.route(), ...changes };
        void this.router.navigate(['/'], { queryParams: routeParams(route), replaceUrl: replace });
    }

    /** Query parameters of the link to a folder of what is listed (the library or a connection), keeping the sort. */
    browseParams(path: string, c = this.route().c) {
        const { sort, desc } = this.route();
        return routeParams({ c, path, q: '', sort, desc });
    }

    /** Query parameters of the link to a folder of the library, from wherever the listing is. */
    libraryParams(path: string) {
        return this.browseParams(path, null);
    }

    /**
     * The address of the listing page showing `changes` to the current route (a folder: `browseParams`), as a link's
     * `href` (what RouterLink makes: under the app's base, so it holds under a virtual directory).
     */
    pageUrl(params: ReturnType<typeof routeParams>): string {
        return this.locations.prepareExternalUrl(
            this.router.serializeUrl(this.router.createUrlTree(['/'], { queryParams: params })),
        );
    }

    setView(view: View): void {
        this.view.set(view);
        writePreference(VIEW_KEY, view);
    }

    /** Loads the first page of the route; `restore` brings back the amount of items and scroll position. */
    async load(restore: RestoreState = {}): Promise<void> {
        const generation = this.generation() + 1;
        this.generation.set(generation);
        const route = this.route();
        // A search typed letter by letter starts a query per pause: the outdated ones stop running on the server.
        this.requests.abort();
        this.requests = new AbortController();
        this.items.set([]);
        this.hasMore.set(false);
        this.total.set(null);
        this.listing.set(null);
        this.siblings.set(null);
        this.loading = null;
        this.selection.set(new Set());
        this.anchor = null;
        this.removedLoaded = 0;
        this.status.set('loading');
        this.error.set(null);
        enterPlace(this.config, this.everywhere() ? null : (route.c ?? null));

        try {
            const minimum = Math.max(this.pageSize(), restore.loaded || 0);
            const page = await this.fetchPage(null, minimum);
            if (generation !== this.generation() || this.leadsToStart(page)) return;
            this.accept(page);
            // The server caps a page (`MaxPageSize`): coming back to more items than that takes the next pages too,
            // or the scroll position below them couldn't be restored.
            while (restore.loaded && this.items().length < restore.loaded && this.hasMore()) {
                const loaded = await this.loadMore();
                if (generation !== this.generation()) return;
                if (!loaded) break;
            }
            this.status.set('ready');
            this.loadSiblings(generation);
            // A search naming tags makes them the "last searched" ones.
            if (/(^|[\s,-])(t|tag):/i.test(route.q)) this.sidebar.refresh();
            afterNextRender(() => restorePosition(restore), { injector: this.injector });
            const reveal = this.revealing;
            this.revealing = null;
            if (reveal !== null && !route.q && parentPath(reveal) === route.path) void this.show(reveal, generation);
        } catch (error) {
            if (generation !== this.generation()) return;
            this.error.set(error instanceof ApiError ? error : new ApiError(0, String(error)));
            this.status.set('error');
        }
    }

    /**
     * Lists the folder of the file `path` and shows the file there (a quick link): what has a viewer opens there, other
     * files are scrolled to and highlighted. Pages of a big folder are loaded until the file is found (`REVEAL_LIMIT`).
     * `fromAnotherPage` (the dashboard): the listing isn't shown, so the folder is listed again even when it was the
     * last one listed.
     */
    reveal(path: string, c: number | null = null, fromAnotherPage = false): void {
        const route = this.route();
        const listed = !route.q && (route.c ?? null) === c && route.path === parentPath(path);
        if (listed && !fromAnotherPage && this.status() === 'ready') {
            void this.show(path, this.generation());
            return;
        }
        this.revealing = path;
        this.navigate({ c, path: parentPath(path), q: '', all: false });
    }

    private async show(path: string, generation: number): Promise<void> {
        while (
            !this.items().some((item) => item.path === path) &&
            this.hasMore() &&
            this.items().length < REVEAL_LIMIT
        ) {
            if (!(await this.loadMore()) || generation !== this.generation()) return;
        }
        const item = this.items().find((candidate) => candidate.path === path);
        if (generation !== this.generation()) return;
        if (!item) {
            const name = baseName(path);
            const limit = REVEAL_LIMIT.toLocaleString();
            this.toasts.show(
                this.hasMore()
                    ? $localize`“${name}:name:” is not among the first ${limit}:limit: items of this folder. \
Scroll down to find it.`
                    : $localize`“${name}:name:” is not in this folder any more.`,
            );

            return;
        }
        this.highlight(path, () => {
            if (isViewable(item)) this.dialogs.viewer()?.open(item);
        });
    }

    /** Highlights the listed item `path` for a moment and scrolls it into view (then runs `then`). */
    highlight(path: string, then?: () => void): void {
        clearTimeout(this.revealTimer);
        this.revealed.set(path);
        this.revealTimer = setTimeout(() => this.revealed.set(null), REVEAL_HIGHLIGHT);
        afterNextRender(
            () => {
                const element = [...document.querySelectorAll('sfe-listing [data-path]')].find(
                    (candidate) => candidate.getAttribute('data-path') === path,
                );
                element?.scrollIntoView?.({ block: 'center' });
                then?.();
            },
            { injector: this.injector },
        );
    }

    /** Fetches the next page (once at a time) and appends it. Resolves false when nothing more is available. */
    loadMore(): Promise<boolean> {
        if (!this.hasMore()) return Promise.resolve(false);
        if (this.loading) return this.loading;

        const generation = this.generation();
        this.loading = this.fetchPage(this.listing())
            .then((page) => {
                if (generation !== this.generation()) return false;
                this.accept(page);
                return true;
            })
            .catch((error: Error) => {
                if (generation !== this.generation()) return false; // cancelled by navigating away
                this.toasts.error($localize`Could not load more items: ${error.message}:reason:`);

                this.hasMore.set(false);
                return false;
            })
            .finally(() => {
                if (generation === this.generation()) this.loading = null;
            });
        return this.loading;
    }

    /**
     * The folder listed changed elsewhere (another tab, another person, a job: the change feed): the part loaded so
     * far is fetched again and replaces the items in place, keeping the scroll position and the selection of what is
     * still there. Searches are left as they are.
     */
    async refresh(): Promise<void> {
        const route = this.route();
        if (route.q || route.c || this.status() !== 'ready' || this.loading) return;
        const generation = this.generation();
        const wanted = Math.max(this.pageSize(), this.items().length);
        const items: LibraryItem[] = [];
        const seen = new Set<string>();
        let page: ListingPage;
        try {
            do {
                page = await this.api.browse(
                    {
                        path: route.path,
                        offset: items.length,
                        limit: wanted - items.length,
                        sort: this.sort(),
                        desc: route.desc,
                    },
                    this.requests.signal,
                );
                if (generation !== this.generation()) return;
                for (const item of page.items) {
                    if (!seen.has(item.path)) {
                        seen.add(item.path);
                        items.push(item);
                    }
                }
            } while (
                items.length < wanted &&
                'offset' in page &&
                page.items.length &&
                page.offset + page.items.length < page.total
            );
        } catch {
            // Seen at the next change, or the next visit.
            return;
        }
        if (generation !== this.generation() || this.loading) return;
        // Browsing pages (searches are not refreshed).
        const last = page as Extract<ListingPage, { offset: number }>;
        this.removedLoaded = 0;
        this.listing.set(last);
        this.items.set(items);
        this.hasMore.set(last.offset + last.items.length < last.total);
        this.total.set({ count: last.total, capped: false });
        const selection = this.selection();
        if (selection.size && [...selection].some((path) => !seen.has(path)))
            this.selection.set(new Set([...selection].filter((path) => seen.has(path))));
    }

    /* ---------- Selection ---------- */

    isSelected(path: string): boolean {
        return this.selection().has(path);
    }

    /**
     * Selects or deselects a file or folder; with `range`, every item listed between the last one clicked and this one
     * too (folders come first in a listing: a range can span both).
     */
    select(item: LibraryItem, selected: boolean, range = false): void {
        let items = [item];
        if (range && this.anchor && this.anchor !== item.path) {
            const listed = this.items();
            const from = listed.findIndex((entry) => entry.path === this.anchor);
            const to = listed.findIndex((entry) => entry.path === item.path);
            if (from >= 0 && to >= 0) items = listed.slice(Math.min(from, to), Math.max(from, to) + 1);
        }
        const selection = new Set(this.selection());
        for (const file of items) {
            if (selected) selection.add(file.path);
            else selection.delete(file.path);
        }
        this.anchor = item.path;
        this.selection.set(selection);
    }

    /** Every file and folder loaded. */
    selectAll(): void {
        this.selection.set(new Set(this.items().map((item) => item.path)));
    }

    clearSelection(): void {
        if (!this.selection().size) return;
        this.anchor = null;
        this.selection.set(new Set());
    }

    /** The selected files, without the folders (what tagging a selection acts on). */
    selectedFiles(): LibraryItem[] {
        const selection = this.selection();
        return this.files().filter((item) => selection.has(item.path));
    }

    /** The selected files and folders, in listing order. */
    selectedItems(): LibraryItem[] {
        const selection = this.selection();
        return this.items().filter((item) => selection.has(item.path));
    }

    /* ---------- Tags of the listed files, kept in step with the tag dialogs ---------- */

    applyFileTags(files: FileTags[]): void {
        const byPath = new Map(files.map((file) => [file.path, file.tags]));
        // Tagging indexes the files it changes.
        this.updateItems((item) =>
            byPath.has(item.path)
                ? { ...item, tags: byPath.get(item.path), indexed: item.indexed === false || item.indexed }
                : item,
        );
        this.sidebar.refresh();
    }

    applyTagChanged(tag: TagDetails): void {
        const summary: TagSummary = {
            id: tag.id,
            name: tag.name,
            displayName: tag.displayName,
            color: tag.color,
            isCategory: tag.isCategory,
            isHidden: tag.isHidden,
        };
        // The display name of tags disambiguated by this one may change too: their chips are refreshed on next load.
        this.updateItems((item) =>
            item.tags?.some((t) => t.id === tag.id)
                ? { ...item, tags: item.tags.map((t) => (t.id === tag.id ? summary : t)) }
                : item,
        );
        this.sidebar.refresh();
    }

    applyTagDeleted(id: number): void {
        this.updateItems((item) =>
            item.tags?.some((t) => t.id === id) ? { ...item, tags: item.tags.filter((t) => t.id !== id) } : item,
        );
        this.sidebar.refresh();
    }

    /**
     * After tagging every file of a folder or every match of a search (ScopeTagsDialog): the listed files of that scope
     * get the change too, without loading the listing again (which would lose the scroll position).
     */
    applyScopeTags(scope: TagScope, change: { add?: TagSummary; remove?: number }): void {
        const route = this.route();
        // A search scope is the listing's own search: every file listed is one of its matches.
        const inScope = scope.query
            ? () => route.q.trim() === scope.query && route.path === scope.path
            : (item: LibraryItem) => {
                  const folder = parentPath(item.path);
                  return (
                      folder === scope.path ||
                      (scope.recursive && (scope.path === '' || folder.startsWith(`${scope.path}/`)))
                  );
              };
        this.updateItems((item) => {
            if (item.kind === 'directory' || !inScope(item)) return item;
            // A folder scope is indexed before it is tagged.
            if (item.indexed === false) item = { ...item, indexed: true };
            const tags = item.tags ?? [];
            if (change.add && !tags.some((t) => t.id === change.add!.id))
                return { ...item, tags: [...tags, change.add] };
            if (change.remove !== undefined && tags.some((t) => t.id === change.remove))
                return { ...item, tags: tags.filter((t) => t.id !== change.remove) };
            return item;
        });
        this.sidebar.refresh();
    }

    /**
     * A file of the library (not of a connection) was opened: it goes to the account's recent files, and its tags
     * become the sidebar's "last viewed" tags.
     */
    reportView(item: LibraryItem): void {
        if (this.config.place() || item.kind === 'directory') return;
        // Neither is worth bothering the user when it fails.
        if (this.config.can(Rights.recentFiles)) this.api.recordRecentFile(item.path).catch(() => undefined);
        if (item.tags?.length)
            this.api.fileViewed(item.path).then(
                () => this.sidebar.refresh(),
                () => undefined,
            );
    }

    private updateItems(change: (item: LibraryItem) => LibraryItem): void {
        this.items.update((items) => {
            let changed = false;
            const updated = items.map((item) => {
                const next = change(item);
                changed ||= next !== item;
                return next;
            });
            return changed ? updated : items;
        });
    }

    /* ---------- Files and folders changed through file management ---------- */

    /**
     * A listed file saved over in this tab (the change feed tells only the others): its new size, time and picture
     * size, so that its preview and the viewer show it as it is now (their addresses carry the time).
     */
    applySaved(
        path: string,
        change: Pick<LibraryItem, 'size' | 'modified'> & Partial<Pick<LibraryItem, 'width' | 'height'>>,
    ): void {
        if (change.modified) markSaved(path, change.modified);
        this.updateItems((item) => (item.path === path ? { ...item, ...change } : item));
    }

    /**
     * A file or folder just made in the folder listed: added where the sort puts it among those loaded (at the start
     * of its kind for other sorts than the name), counted, and highlighted. The scroll position stays.
     */
    applyAdded(item: LibraryItem): void {
        const route = this.route();
        if (
            route.q ||
            parentPath(item.path) !== route.path ||
            this.items().some((existing) => existing.path === item.path)
        )
            return;
        this.items.update((items) => {
            const folder = item.kind === 'directory';
            const sameKind = items
                .map((existing, index) => ({ existing, index }))
                .filter((e) => (e.existing.kind === 'directory') === folder);
            const desc = route.desc;
            const after =
                this.sort() === 'name'
                    ? sameKind.find((e) => compareNames(item.name, e.existing.name) * (desc ? -1 : 1) < 0)
                    : sameKind[0];
            // Folders come first: a folder sorting after every loaded one goes before the first file.
            const index = after?.index ?? (sameKind.length ? sameKind.at(-1)!.index + 1 : folder ? 0 : items.length);
            return [...items.slice(0, index), item, ...items.slice(index)];
        });
        this.listing.update((page) =>
            page && 'directoryCount' in page
                ? {
                      ...page,
                      total: page.total + 1,
                      ...(item.kind === 'directory'
                          ? { directoryCount: page.directoryCount + 1 }
                          : { fileCount: page.fileCount + 1 }),
                  }
                : page,
        );
        this.total.update((total) => total && { ...total, count: total.count + 1 });
        this.highlight(item.path);
    }

    /**
     * The listed item `oldPath` was renamed to `item`: replaced where it is (selected still if it was), and
     * highlighted.
     */
    applyRenamed(oldPath: string, item: LibraryItem): void {
        this.updateItems((existing) => (existing.path === oldPath ? item : existing));
        if (this.selection().has(oldPath)) {
            const selection = new Set(this.selection());
            selection.delete(oldPath);
            selection.add(item.path);
            this.selection.set(selection);
        }
        if (this.anchor === oldPath) this.anchor = item.path;
        this.highlight(item.path);
    }

    /** Listed items just deleted: taken out of the listing, its counts and the selection, without loading it again. */
    applyRemoved(paths: readonly string[]): void {
        const gone = new Set(paths);
        const removed = this.items().filter((item) => gone.has(item.path));
        if (!removed.length) return;
        const folders = removed.filter((item) => item.kind === 'directory').length;
        this.items.update((items) => items.filter((item) => !gone.has(item.path)));
        this.listing.update((page) =>
            page && 'directoryCount' in page
                ? {
                      ...page,
                      total: page.total - removed.length,
                      directoryCount: page.directoryCount - folders,
                      fileCount: page.fileCount - (removed.length - folders),
                  }
                : page,
        );
        this.total.update((total) => total && { ...total, count: Math.max(0, total.count - removed.length) });
        this.removedLoaded += removed.length;
        if ([...this.selection()].some((path) => gone.has(path)))
            this.selection.set(new Set([...this.selection()].filter((path) => !gone.has(path))));
        if (this.anchor && gone.has(this.anchor)) this.anchor = null;
    }

    /* ---------- Pages ---------- */

    /** Items loaded at a time: the search and browse page sizes are separate settings. */
    pageSize(): number {
        const config = this.config.value;
        return this.route().q ? config.searchPageSize : config.pageSize;
    }

    /** The first page, or the one following `previous` (the last page received). */
    private fetchPage(previous: ListingPage | null, limit = this.pageSize()): Promise<ListingPage> {
        const { c, path, q, desc } = this.route();
        const sort = this.sort();
        const signal = this.requests.signal;
        const after = previous && 'next' in previous ? previous.next : null;
        if (q) return searchPage(this.api, this.config, this.route(), { q, path, after, limit, sort, desc }, signal);
        const offset =
            previous && 'offset' in previous
                ? Math.max(0, previous.offset + previous.items.length - this.removedLoaded)
                : 0;
        this.removedLoaded = 0;
        return c
            ? connectionPage(this.api, this.config, c, { path, offset, limit, sort, desc }, signal)
            : this.api.browse({ path, offset, limit, sort, desc }, signal);
    }

    /**
     * Notes where the session's library starts from a library folder's first page; a folder above it (the top, as the
     * library is entered) is replaced by the start folder, in the history too. True when it goes there.
     */
    private leadsToStart(page: ListingPage): boolean {
        const { c, q, path } = this.route();
        if (q || c || !('directoryCount' in page)) return false;
        this.start.set(page.access?.start ?? '');
        if (!this.passesThrough(path)) return false;
        this.navigate({ path: this.start() }, { replace: true });
        return true;
    }

    private accept(page: ListingPage): void {
        this.listing.set(page);
        // A folder changed since its first page (a new folder, a rename) can list an item again on the next one.
        this.items.update((items) => {
            const loaded = new Set(items.map((item) => item.path));
            return [...items, ...page.items.filter((item) => !loaded.has(item.path))];
        });
        this.hasMore.set('hasMore' in page ? page.hasMore : page.offset + page.items.length < page.total);
        // A search counts its matches on its first page only.
        if (!('hasMore' in page)) this.total.set({ count: page.total, capped: false });
        else if (page.total != null) this.total.set({ count: page.total, capped: Boolean(page.totalCapped) });
    }

    /**
     * Fetched after the listing, which comes first: the siblings list the parent folder, which can be a large one.
     * Asked in the sort of the current folder, so "next" is the folder the parent lists after this one.
     */
    private loadSiblings(generation: number): void {
        const { c, path, q, desc } = this.route();
        if (q || c || !path) return;
        this.api
            .siblings({ path, sort: this.sort(), desc }, this.requests.signal)
            .then((siblings) => {
                if (generation === this.generation()) this.siblings.set(siblings);
            })
            .catch(() => {
                /* the previous/next buttons stay disabled */
            });
    }
}

function readView(): View {
    const view = readPreference(VIEW_KEY);
    return VIEWS.includes(view as View) ? (view as View) : 'grid';
}

/** Names as the server sorts them: numbers by value (“Episode 2” before “Episode 10”), case and accents aside. */
function compareNames(a: string, b: string): number {
    return a.localeCompare(b, undefined, { numeric: true, sensitivity: 'base' });
}

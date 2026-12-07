import { LocationStrategy } from '@angular/common';
import { afterNextRender, computed, inject, Injectable, Injector, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Api, ApiError } from '../core/api/api.service';
import { ConfigService, markSaved } from '../core/config.service';
import { Rights } from '../core/rights';
import { isViewable } from '../formats/formats';
import { LibraryItem } from '../core/models/models';
import { FileTags, TagDetails, TagScope, TagSummary } from '../core/models/tag.models';
import { FolderSiblings, ListingEdit, ListingPage } from './library.models';
import { parentPath, pathDepth } from '../core/paths';
import { ToastService } from '../core/feedback/toast.service';
import { restorePosition } from './items/listing-position';
import { SidebarService } from './sidebar/sidebar.service';
import { currentSort, folderOrderOf, LibraryRoute, RestoreState, routeParams } from './library-route';
import { enterPlace } from './connection-pages';
import { ListingSelection } from './listing-selection';
import { ListingReveal } from './listing-reveal';
import { ListingItems } from './listing-items';
import { ListingPages } from './listing-pages';
import { ItemChange, fileTagsChange, scopeTagsChange, tagChangedChange, tagDeletedChange } from './listing-tags';
import { browseAgain } from './listing-refresh';
import { folderAllows } from './listing-access';
import { ListingTimeline } from './listing-timeline';
import { readView, View, writeView } from './listing-view';
import { ListingStacks } from './stacks/listing-stacks';

export { REVEAL_LIMIT } from './listing-reveal';
export { VIEWS } from './listing-view';
export type { View } from './listing-view';

/**
 * The listing page's state: the route (folder or search), the items loaded so far page by page, the folders around
 * the browsed one, and the files selected for tagging. Components render it; navigation goes through `navigate`.
 * The items and counts are kept by `ListingItems`, the selection by `ListingSelection`, a file shown in its folder
 * by `ListingReveal`.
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

    readonly route = signal<LibraryRoute>({ path: '', q: '', sort: '', desc: false });
    readonly view = signal<View>(readView());
    private readonly loaded = new ListingItems();
    readonly items = this.loaded.items;
    /** The last browse or search page received. */
    readonly listing = this.loaded.listing;
    /** The folders before and after the one browsed, see `loadSiblings`. */
    readonly siblings = signal<FolderSiblings | null>(null);
    readonly hasMore = this.loaded.hasMore;
    /** Number of items of the folder, or of the search's matches (`capped`: at least that many); null when unknown. */
    readonly total = this.loaded.total;
    readonly status = signal<'loading' | 'ready' | 'error'>('loading');
    readonly error = signal<ApiError | null>(null);
    /** Bumped on navigation so stale responses are dropped; components reset their per-listing state on it. */
    readonly generation = signal(0);
    /** The last rename or removal this tab applied (`applyRenamed`, `applyRemoved`). */
    readonly lastEdit = signal<ListingEdit | null>(null);
    private readonly picked = new ListingSelection(this);
    /** Paths of the selected files and folders (tagged, renamed... together); cleared on navigation. */
    readonly selection = this.picked.paths;
    private readonly reveals = new ListingReveal(this);
    /** The file `reveal` just showed, highlighted for a moment. */
    readonly revealed = this.reveals.revealed;

    /** The one folder that folder rules lead the session to (`access.start`), with all it sees; '' for the top. */
    readonly start = signal('');
    private loading: Promise<boolean> | null = null;
    private readonly pages = new ListingPages(this, this.loaded);

    /** The loaded files that have a viewer (media, text...), in order, a stack once: what the viewer steps through. */
    readonly viewable = computed(() => this.stacks.files().filter(isViewable));
    readonly folders = computed(() => this.items().filter((item) => item.kind === 'directory'));
    /** The loaded files (not folders), in listing order. */
    readonly files = computed(() => this.items().filter((item) => item.kind !== 'directory'));
    readonly searching = computed(() => Boolean(this.route().q || this.route().col));
    /** Pairs and stacks shown as one tile (picture-stacks.md): not in the timeline nor the search everywhere. */
    readonly stacks = new ListingStacks({ files: this.files, flat: () => this.timeline() || this.everywhere() });
    /** The timeline view (timeline.md): pictures and videos by date; not in connections, collections, everywhere. */
    readonly timeline = computed(
        () => this.view() === 'timeline' && !this.route().c && !this.route().col && !this.everywhere(),
    );
    /** What the timeline view needs of the listing: starting at a month, reading back, going back to a place. */
    readonly timelineRun = new ListingTimeline(this.generation, this.loaded, this.pages, () => (this.loading = null));
    /** The search runs in every location the session uses, each apart (`EverywhereComponent`), not in the listing. */
    readonly everywhere = computed(() => Boolean(this.route().q && this.route().all));
    /** The order this library folder keeps of its own (folder-order.md); null for the others and searches. */
    readonly folderOrder = computed(() => folderOrderOf(this.route(), this.listing()));
    /** The order the items are listed in: the folder's own, else the route's. */
    readonly sort = computed(() => (this.timeline() ? 'taken' : this.ownOrRouteSort()));
    readonly descending = computed(() => this.timeline() || (this.folderOrder()?.descending ?? this.route().desc));
    private readonly ownOrRouteSort = () => this.folderOrder()?.field ?? currentSort(this.route());
    readonly folderOrders = (): boolean => this.config.can(Rights.folderOrder);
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
        return this.config.can(right) && folderAllows(this.folderAccess(), right, item);
    }

    /** `path`, a library folder, is above `start`: the session only passes through it, never stays there. */
    passesThrough(path: string): boolean {
        return !this.route().c && pathDepth(path) < pathDepth(this.start());
    }

    /** Cancelled when the listing changes. */
    get signal(): AbortSignal {
        return this.pages.signal;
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
        const timeline = this.timeline();
        this.view.set(view);
        writeView(view);
        if (timeline !== this.timeline()) void this.load();
    }

    /** Loads the first page of the route; `restore` brings back the amount of items and scroll position. */
    async load(restore: RestoreState = {}): Promise<void> {
        const generation = this.generation() + 1;
        this.generation.set(generation);
        const route = this.route();
        this.reset();
        enterPlace(this.config, this.everywhere() ? null : (route.c ?? null));

        // The timeline goes back to a place from its counts (`ListingTimeline.restore`), not from the top.
        const timeline = this.timelineRun.starting(this.timeline(), restore);
        try {
            const minimum = timeline ? this.pageSize() : Math.max(this.pageSize(), restore.loaded || 0);
            const page = await this.pages.fetch(null, minimum);
            if (generation !== this.generation() || this.leadsToStart(page)) return;
            this.loaded.accept(page);
            // The server caps a page (`MaxPageSize`): coming back to more items than that takes the next pages too,
            // or the scroll position below them couldn't be restored.
            while (!timeline && restore.loaded && this.items().length < restore.loaded && this.hasMore()) {
                const loaded = await this.loadMore();
                if (generation !== this.generation()) return;
                if (!loaded) break;
            }
            this.status.set('ready');
            this.pages.loadSiblings(generation);
            // A search naming tags makes them the "last searched" ones.
            if (/(^|[\s,-])(t|tag):/i.test(route.q)) this.sidebar.refresh();
            if (!timeline) afterNextRender(() => restorePosition(restore), { injector: this.injector });
            this.reveals.listed(route, generation);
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
        this.reveals.reveal(path, c, fromAnotherPage);
    }

    /** Fetches the next page (once at a time) and appends it. Resolves false when nothing more is available. */
    loadMore(): Promise<boolean> {
        if (!this.hasMore()) return Promise.resolve(false);
        if (this.loading) return this.loading;

        const generation = this.generation();
        this.loading = this.pages
            .fetch(this.listing())
            .then((page) => {
                if (generation !== this.generation()) return false;
                this.loaded.accept(page);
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
        if (this.searching() || route.c || this.timeline() || this.status() !== 'ready' || this.loading) return;
        const generation = this.generation();
        const wanted = Math.max(this.pageSize(), this.items().length);
        const folder = { path: route.path, sort: this.sort(), desc: this.descending() };
        const current = () => generation === this.generation();
        const again = await browseAgain(this.api, folder, wanted, this.pages.signal, current);
        if (!again || !current() || this.loading) return;
        this.loaded.replace(again.loaded, again.last);
        this.picked.keepOnly(again.loaded);
    }

    isSelected(path: string): boolean {
        return this.picked.has(path);
    }

    /**
     * Selects or deselects a file or folder; with `range`, every item listed between the last one clicked and this one
     * too (folders come first in a listing: a range can span both).
     */
    select(item: LibraryItem, selected: boolean, range = false): void {
        this.picked.select(item, selected, range);
    }

    /** Every file and folder loaded. */
    selectAll(): void {
        this.picked.selectAll();
    }

    clearSelection(): void {
        this.picked.clear();
    }

    /** The selected files, without the folders (what tagging a selection acts on); all the files of a stack. */
    selectedFiles(): LibraryItem[] {
        return this.selectedItems().filter((item) => item.kind !== 'directory');
    }

    /** The selected files and folders, in listing order; all the files of a stack selected. */
    selectedItems(): LibraryItem[] {
        const selection = this.selection();
        return this.stacks.withParts(this.items().filter((item) => selection.has(item.path)));
    }

    /** Files whose tags a tag dialog just changed: their listed copies get the new tags. */
    applyFileTags(files: FileTags[]): void {
        this.changeTags(fileTagsChange(files));
    }

    /** A tag edited in the tag dialogs: the listed files show it as it is now. */
    applyTagChanged(tag: TagDetails): void {
        this.changeTags(tagChangedChange(tag));
    }

    /** A tag deleted in the tag dialogs: taken off the listed files. */
    applyTagDeleted(id: number): void {
        this.changeTags(tagDeletedChange(id));
    }

    /**
     * After tagging every file of a folder or every match of a search (ScopeTagsDialog): the listed files of that scope
     * get the change too, without loading the listing again (which would lose the scroll position).
     */
    applyScopeTags(scope: TagScope, change: { add?: TagSummary; remove?: number }): void {
        this.changeTags(scopeTagsChange(this.route(), scope, change));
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

    /**
     * A listed file saved over in this tab (the change feed tells only the others): its new size, time and picture
     * size, so that its preview and the viewer show it as it is now (their addresses carry the time).
     */
    applySaved(
        path: string,
        change: Pick<LibraryItem, 'size' | 'modified'> & Partial<Pick<LibraryItem, 'width' | 'height'>>,
    ): void {
        if (change.modified) markSaved(path, change.modified);
        this.loaded.change((item) => (item.path === path ? { ...item, ...change } : item));
    }

    /**
     * A file or folder just made in the folder listed: added where the sort puts it among those loaded (at the start
     * of its kind for other sorts than the name), counted, and highlighted. The scroll position stays.
     */
    applyAdded(item: LibraryItem): void {
        const route = this.route();
        if (
            this.searching() ||
            this.timeline() ||
            parentPath(item.path) !== route.path ||
            this.items().some((existing) => existing.path === item.path)
        )
            return;
        this.loaded.add(item, this.sort() === 'name', this.descending());
        this.highlight(item.path);
    }

    /**
     * The listed item `oldPath` was renamed to `item`: replaced where it is (selected still if it was), and
     * highlighted.
     */
    applyRenamed(oldPath: string, item: LibraryItem): void {
        this.loaded.change((existing) => (existing.path === oldPath ? item : existing));
        this.picked.renamed(oldPath, item.path);
        this.lastEdit.set({ kind: 'renamed', from: oldPath, item });
        this.highlight(item.path);
    }

    /** Listed items just deleted: taken out of the listing, its counts and the selection, without loading it again. */
    applyRemoved(paths: readonly string[]): void {
        const gone = new Set(paths);
        this.lastEdit.set({ kind: 'removed', paths });
        if (this.loaded.remove(gone)) this.picked.removed(gone);
    }

    /** Items loaded at a time: the search and browse page sizes are separate settings. */
    pageSize(): number {
        return this.pages.pageSize();
    }

    /** Highlights the listed item `path` for a moment and scrolls it into view (then runs `then`). */
    private highlight(path: string, then?: () => void): void {
        this.reveals.highlight(path, then);
    }

    private changeTags(change: ItemChange): void {
        this.loaded.change(change);
        this.sidebar.refresh();
    }

    /** Before a new listing: nothing loaded, selected or counted, the previous listing's requests cancelled. */
    private reset(): void {
        this.pages.restart();
        this.loaded.clear();
        this.siblings.set(null);
        this.loading = null;
        this.picked.reset();
        this.status.set('loading');
        this.error.set(null);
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
}

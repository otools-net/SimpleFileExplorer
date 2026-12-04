import { computed, inject, Injectable, signal } from '@angular/core';
import { Api } from '../../core/api/api.service';
import { ConfigService } from '../../core/config.service';
import { icu } from '../../core/i18n/icu';
import { QuickLink, SearchLinkAdd } from '../library.models';
import { baseName } from '../../core/paths';
import { Rights } from '../../core/rights';
import { ToastService } from '../../core/feedback/toast.service';
import { ListingStore } from '../listing.store';

/** Drag data of folders and files of the page (a JSON array of paths): dropped on the quick links, they are added. */
export const DRAG_ITEMS = 'application/x-sfe-paths';
/** Drag data of a quick link being moved in its list (its `linkKey`). */
export const DRAG_LINK = 'application/x-sfe-quick-link';

type Change = 'load' | 'add' | 'move' | 'remove' | 'save' | 'rename';

/** A saved search of the quick links (its `query` is set). */
export function isSearchLink(link: QuickLink): boolean {
    return link.query != null;
}

/**
 * What names a link in the list: a folder's or file's path, or `/` and the id of a saved search (a path relative to
 * the library root never starts with `/`, and several searches may search the same folder).
 */
export function linkKey(link: QuickLink): string {
    return isSearchLink(link) ? `/${link.id}` : link.path;
}

/**
 * The signed-in user's quick links in the library (the sidebar's first section), kept on the server: adding,
 * moving and removing answer the whole list, which replaces the one shown. Hidden without `account.quickLinks`
 * (visitors without an account never have it).
 */
@Injectable({ providedIn: 'root' })
export class QuickLinksService {
    private readonly api = inject(Api);
    private readonly config = inject(ConfigService);
    private readonly store = inject(ListingStore);
    private readonly toasts = inject(ToastService);

    private sequence = 0;
    readonly links = signal<QuickLink[]>([]);
    readonly loaded = signal(false);
    /** Folders or files of the page are being dragged: the quick links show they take them. */
    readonly dragging = signal(false);

    readonly enabled = computed(() => this.config.rights().has(Rights.quickLinks));
    /** Items of the listing may become links: not a connection's (links are the library's paths). */
    readonly addable = computed(() => this.enabled() && !this.config.place());
    /** The folders and files that are quick links (not the folders that saved searches search). */
    readonly paths = computed(
        () =>
            new Set(
                this.links()
                    .filter((link) => !isSearchLink(link))
                    .map((link) => link.path),
            ),
    );
    /** The saved searches, in their order in the list. */
    readonly searches = computed(() => this.links().filter(isSearchLink));

    has(path: string): boolean {
        return this.paths().has(path);
    }

    async load(): Promise<void> {
        if (!this.enabled()) return;
        await this.change(() => this.api.quickLinks(), null, 'load');
        this.loaded.set(true);
    }

    /** Adds `paths` before the link at `position` (at the end without one); those already there move. */
    add(paths: string[], position: number | null = null): Promise<boolean> {
        const added = paths.filter((path) => !this.has(path));
        const message =
            added.length === 1
                ? $localize`Added “${this.nameOf(added[0])}:name:” to the quick links.`
                : added.length
                  ? icu($localize`{count, plural, one {# item} other {# items}} added to the quick links.`, {
                        count: added.length,
                    })
                  : null;
        return this.change(() => this.api.addQuickLinks(paths, position), message, 'add');
    }

    /** Moves the link `key` (`linkKey`) before the one at `position` of the list (its length: to the end). */
    move(key: string, position: number): Promise<boolean> {
        const id = this.searchId(key);
        return this.change(
            () => (id != null ? this.api.moveQuickLinks([id], position) : this.api.addQuickLinks([key], position)),
            null,
            'move',
        );
    }

    /** Removes the link `key` (`linkKey`): a folder's or file's path, or a saved search's key. */
    remove(key: string): Promise<boolean> {
        const name = this.nameOf(key);
        const id = this.searchId(key);
        return this.change(
            () => (id != null ? this.api.removeQuickLinkId(id) : this.api.removeQuickLink(key)),
            $localize`Removed “${name}:name:” from the quick links.`,
            'remove',
        );
    }

    /** Saves a search at the end of the quick links. */
    saveSearch(search: SearchLinkAdd): Promise<boolean> {
        return this.change(
            () => this.api.addSearchLink(search),
            $localize`Saved the search “${search.name}:name:” in the quick links.`,
            'save',
        );
    }

    /** Gives the saved search `link` a new name. */
    rename(link: QuickLink, name: string): Promise<boolean> {
        const id = link.id;
        if (id == null) return Promise.resolve(false);
        return this.change(() => this.api.renameSearchLink(id, name), null, 'rename');
    }

    /** Adds the folder or file, or removes it when it is a quick link already (the pin buttons). */
    toggle(path: string): Promise<boolean> {
        return this.has(path) ? this.remove(path) : this.add([path]);
    }

    /**
     * What a drag started on `target` carries to the quick links: the folder or file under it (a listed item, a
     * breadcrumb), or every selected item when it is one of them; null for anything else.
     */
    dragPaths(target: EventTarget | null): string[] | null {
        const element = target instanceof Element ? target.closest<HTMLElement>('[data-path]') : null;
        const path = element?.getAttribute('data-path');
        if (!element || path == null || element.closest('.quick-links')) return null;
        return this.store.isSelected(path) ? this.store.selectedItems().map((item) => item.path) : [path];
    }

    /** The name shown for the link `key`: the link's, else the last segment (the library's name for the root). */
    private nameOf(key: string): string {
        return this.find(key)?.name || baseName(key) || this.config.config()?.rootName || '';
    }

    private find(key: string): QuickLink | undefined {
        return this.links().find((link) => linkKey(link) === key);
    }

    /** The id of the saved search `key`; null for a link to a folder or file. */
    private searchId(key: string): number | null {
        const link = this.find(key);
        return link && isSearchLink(link) ? (link.id ?? null) : null;
    }

    /**
     * Runs a request answering the list; only the last one sent sets it. Says `done` once done, the error otherwise
     * (what could not be done: `action`).
     */
    private async change(request: () => Promise<QuickLink[]>, done: string | null, action: Change): Promise<boolean> {
        const sequence = ++this.sequence;
        try {
            const links = await request();
            if (sequence === this.sequence) this.links.set(links);
            if (done) this.toasts.show(done);
            return true;
        } catch (error) {
            this.toasts.error(notChanged(action, (error as Error).message));

            return false;
        }
    }
}

/** The error toast of a change of the quick links: what could not be done, then the server's reason. */
function notChanged(action: Change, reason: string): string {
    return icu(
        $localize`{action, select, \
load {Could not read the quick links: {reason}} \
add {Could not add to the quick links: {reason}} \
move {Could not move the quick link: {reason}} \
save {Could not save the search: {reason}} \
rename {Could not rename the search: {reason}} \
other {Could not remove the quick link: {reason}}}`,
        { action, reason },
    );
}

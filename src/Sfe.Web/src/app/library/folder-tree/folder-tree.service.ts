import { computed, effect, inject, Injectable, signal, untracked } from '@angular/core';
import { Api, ApiError } from '../../core/api/api.service';
import { ConfigService } from '../../core/config.service';
import { readPreference, writePreference } from '../../core/browser/preferences';
import { parentPath } from '../../core/paths';
import { ChangeFeed } from '../change-feed.service';
import { SubFolder } from '../library.models';
import { ancestors, LoadedChildren, TreeRow, treeRows, TreeState, withPage } from './folder-tree-rows';

/** Sub-folders asked for at a time. */
export const TREE_PAGE = 200;
/** Pages read at most to find the folder listed among its parent's sub-folders (`reveal`). */
export const REVEAL_PAGES = 10;
/** Changes close together (a move touches two folders, an upload of a folder many) are applied once. */
const SETTLE = 400;
/** Sub-folders read again at most when a folder changed (the first ones). */
const REFRESH_LIMIT = 5 * TREE_PAGE;
/** Folders kept open per space in this browser (the last opened). */
const MAX_OPEN = 300;
const OPEN_PREFERENCE = 'sfe.folderTree.open';

const EMPTY: TreeState = { nodes: new Map(), children: new Map(), expanded: new Set() };

/**
 * The folder tree's state (agents/docs/features/folder-tree.md): the library's folders read so far, page by page, and
 * those opened, kept per space in this browser. Shared by the sidebar's pane and the phones' sheet.
 */
@Injectable({ providedIn: 'root' })
export class FolderTree {
    private readonly api = inject(Api);
    private readonly config = inject(ConfigService);
    private readonly state = signal<TreeState>(EMPTY);
    /** The space whose folders the state holds. */
    private space: number | null | undefined = undefined;
    /** The reads under way, by folder: a second ask waits for the first. */
    private readonly reads = new Map<string, Promise<void>>();
    /** Folders changed (the change feed), applied once the changes settle. */
    private readonly changes = new Set<string>();
    private changeTimer: ReturnType<typeof setTimeout> | undefined;

    /** The root of the tree: the library. */
    readonly root = computed<SubFolder>(() => ({
        name: this.config.config()?.rootName ?? '',
        path: '',
        hasChildren: true,
    }));
    readonly rows = computed<TreeRow[]>(() => treeRows(this.state(), this.root()));

    constructor() {
        // A folder shown open whose sub-folders weren't read (kept open from another visit) reads them.
        effect(() => {
            const unread = this.rows().filter(
                (row) => row.kind === 'folder' && row.expanded && !this.state().children.has(row.node.path),
            );
            untracked(() => unread.forEach((row) => row.kind === 'folder' && void this.load(row.node.path)));
        });
        // Folders created, renamed, moved or deleted, by this tab, another one or a job: the tree follows.
        inject(ChangeFeed).listen((change) => this.changedLater(change.path), { own: true });
    }

    /** Starts over when the space changed (another library), with the folders this browser kept open there. */
    sync(): void {
        const space = this.config.config()?.tenant?.id ?? null;
        if (space === this.space) return;
        this.space = space;
        this.state.set({ ...EMPTY, expanded: new Set(['', ...readOpen(space)]) });
        void this.load('');
    }

    isExpanded(path: string): boolean {
        return this.state().expanded.has(path);
    }

    /** Opens or closes a folder; its sub-folders are read the first time. */
    toggle(path: string): void {
        if (this.isExpanded(path)) this.collapse(path);
        else void this.expand(path);
    }

    async expand(path: string): Promise<void> {
        this.setExpanded(path, true);
        const loaded = this.state().children.get(path);
        // A read under way (the root's, when the page opens) is waited for.
        if (!loaded || loaded.failed || loaded.loading) await this.load(path);
    }

    collapse(path: string): void {
        this.setExpanded(path, false);
    }

    /** Reads the next page of `path`'s sub-folders (the "more" line came into view). */
    more(path: string): Promise<void> {
        return this.load(path, true);
    }

    /**
     * Opens the folders down to `path`'s parent and reads their pages until each next one is there (at most
     * `REVEAL_PAGES` pages each): the folder listed shows in the tree. False when one couldn't be found.
     */
    async reveal(path: string): Promise<boolean> {
        const chain = [...ancestors(path), path];
        for (let index = 1; index < chain.length; index++) {
            await this.expand(chain[index - 1]);
            if (!(await this.findAmongLoaded(chain[index]))) return false;
        }
        return true;
    }

    /**
     * A folder changed (the change feed): its sub-folders are read again when they were, as many as were loaded; one
     * not read yet may now hold folders.
     */
    async changed(path: string): Promise<void> {
        const loaded = this.state().children.get(path);
        if (!loaded) {
            this.forgetWhetherFull(path);
            return;
        }
        await this.load(path, false, Math.min(REFRESH_LIMIT, Math.max(TREE_PAGE, loaded.paths.length)));
    }

    private changedLater(path: string): void {
        this.changes.add(path);
        clearTimeout(this.changeTimer);
        this.changeTimer = setTimeout(() => {
            const changed = [...this.changes];
            this.changes.clear();
            changed.forEach((folder) => void this.changed(folder));
        }, SETTLE);
    }

    /**
     * Reads a page of `path`'s sub-folders: the next one (`more`), or the first `count` again. A read already under way
     * for the folder is waited for instead.
     */
    private load(path: string, more = false, count = TREE_PAGE): Promise<void> {
        const running = this.reads.get(path);
        if (running) return running;
        const loaded = this.state().children.get(path);
        if (more && !loaded?.next) return Promise.resolve();
        this.setChildren(path, { paths: [], total: 0, next: null, ...loaded, loading: true });
        const read = this.read(path, more ? (loaded?.next ?? undefined) : undefined, more ? TREE_PAGE : count)
            .catch((error: unknown) => this.failed(path, error))
            .finally(() => this.reads.delete(path));
        this.reads.set(path, read);
        return read;
    }

    /** Reads `count` sub-folders of `path` after `after` (from the first when undefined), page by page. */
    private async read(path: string, after: string | undefined, count: number): Promise<void> {
        let reset = after === undefined;
        do {
            const page = await this.api.subFolders({ path, after, limit: Math.min(count, TREE_PAGE) });
            this.state.update((state) => ({ ...state, ...withPage(state, page, reset) }));
            count -= page.items.length;
            after = page.next ?? undefined;
            reset = false;
        } while (count > 0 && after !== undefined);
    }

    /** Reads pages of `folder`'s parent until `folder` is among them; false when it isn't there. */
    private async findAmongLoaded(folder: string): Promise<boolean> {
        const parent = parentPath(folder);
        for (let page = 0; page < REVEAL_PAGES; page++) {
            const loaded = this.state().children.get(parent);
            if (loaded?.paths.includes(folder)) return true;
            if (!loaded?.next) return false;
            await this.more(parent);
        }
        return this.state().children.get(parent)?.paths.includes(folder) ?? false;
    }

    /**
     * A folder that couldn't be read: gone (404) is closed and forgotten; else what was read stays, marked failed
     * (opening it again tries again: never a loop of reads while the server doesn't answer).
     */
    private failed(path: string, error: unknown): void {
        const gone = error instanceof ApiError && error.status === 404;
        this.state.update((state) => {
            const children = new Map(state.children);
            const loaded = children.get(path);
            if (gone) children.delete(path);
            else children.set(path, { paths: [], total: 0, next: null, ...loaded, loading: false, failed: true });
            return { ...state, children };
        });
        if (gone) this.setExpanded(path, false);
    }

    /** `path`'s sub-folders weren't read: whether it holds some is unknown again (its arrow shows). */
    private forgetWhetherFull(path: string): void {
        const node = this.state().nodes.get(path);
        if (!node || node.hasChildren === true) return;
        this.state.update((state) => ({
            ...state,
            nodes: new Map(state.nodes).set(path, { ...node, hasChildren: null }),
        }));
    }

    private setChildren(path: string, children: LoadedChildren): void {
        this.state.update((state) => ({ ...state, children: new Map(state.children).set(path, children) }));
    }

    private setExpanded(path: string, open: boolean): void {
        const expanded = new Set(this.state().expanded);
        // The last opened last: the oldest are forgotten first.
        expanded.delete(path);
        if (open) expanded.add(path);
        this.state.update((state) => ({ ...state, expanded }));
        writeOpen(
            this.space ?? null,
            [...expanded].filter((folder) => folder !== ''),
        );
    }
}

function openKey(space: number | null): string {
    return space === null ? OPEN_PREFERENCE : `${OPEN_PREFERENCE}.${space}`;
}

function readOpen(space: number | null): string[] {
    try {
        const value: unknown = JSON.parse(readPreference(openKey(space), '[]'));
        return Array.isArray(value) ? value.filter((path): path is string => typeof path === 'string') : [];
    } catch {
        return [];
    }
}

function writeOpen(space: number | null, paths: string[]): void {
    writePreference(openKey(space), JSON.stringify(paths.slice(-MAX_OPEN)));
}

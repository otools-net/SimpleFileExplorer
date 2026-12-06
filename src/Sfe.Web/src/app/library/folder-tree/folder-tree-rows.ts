import { SubFolder, SubFolderPage } from '../library.models';

/** A folder's sub-folders loaded so far (`GET browse/folders`, page after page). */
export interface LoadedChildren {
    /** Their paths, in the server's order. */
    readonly paths: readonly string[];
    readonly total: number;
    /** The `after` of the next page; null once every page is loaded. */
    readonly next: string | null;
    readonly loading: boolean;
    /** The last read failed (not a 404): opening the folder again tries again. */
    readonly failed?: boolean;
}

/** A line of the tree: a folder, or the line that loads the next page of a folder's sub-folders. */
export type TreeRow =
    | {
          readonly kind: 'folder';
          readonly node: SubFolder;
          readonly depth: number;
          readonly expanded: boolean;
          readonly loading: boolean;
      }
    | { readonly kind: 'more'; readonly parent: string; readonly depth: number; readonly loading: boolean };

/** What the tree knows: the folders seen, the sub-folders loaded, the folders opened. */
export interface TreeState {
    readonly nodes: ReadonlyMap<string, SubFolder>;
    readonly children: ReadonlyMap<string, LoadedChildren>;
    readonly expanded: ReadonlySet<string>;
}

/** The lines shown: the root, then each opened folder's sub-folders below it, depth first. */
export function treeRows(state: TreeState, root: SubFolder): TreeRow[] {
    const rows: TreeRow[] = [];
    const add = (node: SubFolder, depth: number): void => {
        const loaded = state.children.get(node.path);
        const expanded = state.expanded.has(node.path) && node.hasChildren !== false;
        rows.push({ kind: 'folder', node, depth, expanded, loading: !!loaded?.loading && !loaded.paths.length });
        if (!expanded || !loaded) return;
        for (const path of loaded.paths) {
            const child = state.nodes.get(path);
            if (child) add(child, depth + 1);
        }
        if (loaded.next !== null && loaded.paths.length)
            rows.push({ kind: 'more', parent: node.path, depth: depth + 1, loading: loaded.loading });
    };
    add(root, 0);
    return rows;
}

/** `children` with `page` added to what was loaded of its folder (`reset`: in place of it). */
export function withPage(state: TreeState, page: SubFolderPage, reset: boolean): Pick<TreeState, 'nodes' | 'children'> {
    const nodes = new Map(state.nodes);
    for (const item of page.items) nodes.set(item.path, item);
    const before = reset ? [] : (state.children.get(page.path)?.paths ?? []);
    const seen = new Set(before);
    const paths = [...before, ...page.items.map((item) => item.path).filter((path) => !seen.has(path))];
    const children = new Map(state.children);
    children.set(page.path, { paths, total: page.total, next: page.next, loading: false });
    // A folder whose sub-folders were read knows whether it has some.
    const parent = nodes.get(page.path);
    if (parent && page.path) nodes.set(page.path, { ...parent, hasChildren: paths.length > 0 });
    return { nodes, children };
}

/** The folders from the root down to `path`'s parent: those to open to show it (empty for the root). */
export function ancestors(path: string): string[] {
    if (!path) return [];
    const parts = path.split('/');
    return parts.map((_, index) => parts.slice(0, index).join('/'));
}

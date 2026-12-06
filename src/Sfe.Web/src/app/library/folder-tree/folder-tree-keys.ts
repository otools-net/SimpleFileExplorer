import { pressed } from '../../keys/key-binding';
import { TREE_KEYS } from './folder-tree-key-bindings';
import { TreeRow } from './folder-tree-rows';

/** What a key does in the tree: focus another line, open or close a folder, or list it. */
export type TreeKeyAction =
    | { readonly kind: 'focus'; readonly index: number }
    | { readonly kind: 'expand' | 'collapse' | 'show'; readonly path: string };

/**
 * The action of `event` on the tree whose folder at `index` of `rows` has the focus; null when the key isn't the
 * tree's (it goes on to the page). The lines that load more aren't focused: the arrows pass them.
 */
export function treeKeyAction(event: KeyboardEvent, rows: readonly TreeRow[], index: number): TreeKeyAction | null {
    const row = rows[index];
    if (!row || row.kind !== 'folder') return null;
    if (pressed(event, TREE_KEYS.previous)) return focus(rows, index, -1);
    if (pressed(event, TREE_KEYS.next)) return focus(rows, index, 1);
    if (pressed(event, TREE_KEYS.first)) return focus(rows, -1, 1);
    if (pressed(event, TREE_KEYS.last)) return focus(rows, rows.length, -1);
    if (pressed(event, TREE_KEYS.show)) return { kind: 'show', path: row.node.path };
    if (pressed(event, TREE_KEYS.open)) {
        if (!row.expanded) return row.node.hasChildren === false ? null : { kind: 'expand', path: row.node.path };
        return rows[index + 1]?.kind === 'folder' && rows[index + 1].depth > row.depth
            ? { kind: 'focus', index: index + 1 }
            : null;
    }
    if (pressed(event, TREE_KEYS.close)) {
        if (row.expanded && row.depth > 0) return { kind: 'collapse', path: row.node.path };
        let parent = index - 1;
        while (parent >= 0 && rows[parent].depth >= row.depth) parent--;
        return parent >= 0 ? { kind: 'focus', index: parent } : null;
    }
    return null;
}

/** The next folder line from `index` going `step`; the line itself when there is none. */
function focus(rows: readonly TreeRow[], index: number, step: 1 | -1): TreeKeyAction {
    let at = index + step;
    while (rows[at] && rows[at].kind !== 'folder') at += step;
    return { kind: 'focus', index: rows[at] ? at : Math.min(Math.max(index, 0), rows.length - 1) };
}

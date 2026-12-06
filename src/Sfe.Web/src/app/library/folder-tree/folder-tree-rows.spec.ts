import { SubFolder } from '../library.models';
import { ancestors, TreeRow, treeRows, TreeState, withPage } from './folder-tree-rows';
import { treeKeyAction } from './folder-tree-keys';

const folder = (path: string, hasChildren: boolean | null = true): SubFolder => ({
    name: path.split('/').at(-1) ?? '',
    path,
    hasChildren,
});
const ROOT = folder('');
const EMPTY: TreeState = { nodes: new Map(), children: new Map(), expanded: new Set(['']) };
const key = (key: string, more: KeyboardEventInit = {}) => new KeyboardEvent('keydown', { key, ...more });
const names = (rows: TreeRow[]) => rows.map((row) => (row.kind === 'folder' ? row.node.path : `more:${row.parent}`));

describe('folder tree rows', () => {
    const page = (path: string, items: SubFolder[], next: string | null = null) => ({
        path,
        items,
        total: items.length + (next ? 10 : 0),
        next,
    });

    function state(expanded: string[] = ['']): TreeState {
        let tree: TreeState = { ...EMPTY, expanded: new Set(expanded) };
        tree = { ...tree, ...withPage(tree, page('', [folder('a'), folder('b', false)]), true) };
        tree = { ...tree, ...withPage(tree, page('a', [folder('a/x', false)], 'x'), true) };
        return tree;
    }

    it('lists the opened folders depth first, with a line for the next page', () => {
        expect(names(treeRows(state(), ROOT))).toEqual(['', 'a', 'b']);
        expect(names(treeRows(state(['', 'a']), ROOT))).toEqual(['', 'a', 'a/x', 'more:a', 'b']);
        const rows = treeRows(state(['', 'a']), ROOT);
        expect(rows[2]).toEqual(expect.objectContaining({ depth: 2, expanded: false }));
    });

    it('adds a page to what was loaded, and a folder read knows whether it has sub-folders', () => {
        const tree = state(['', 'a']);
        const more = withPage(tree, page('a', [folder('a/x'), folder('a/y')]), false);
        expect(more.children.get('a')?.paths).toEqual(['a/x', 'a/y']);
        expect(more.children.get('a')?.next).toBeNull();

        const empty = withPage(tree, page('a', []), true);
        expect(empty.nodes.get('a')?.hasChildren).toBe(false);
    });

    it('names the folders to open to show a path', () => {
        expect(ancestors('')).toEqual([]);
        expect(ancestors('a/b/c')).toEqual(['', 'a', 'a/b']);
    });

    describe('keys', () => {
        const rows = treeRows(state(['', 'a']), ROOT);

        it('move through the folders, passing the line of the next page', () => {
            expect(treeKeyAction(key('ArrowDown'), rows, 2)).toEqual({ kind: 'focus', index: 4 });
            expect(treeKeyAction(key('ArrowUp'), rows, 4)).toEqual({ kind: 'focus', index: 2 });
            expect(treeKeyAction(key('Home'), rows, 4)).toEqual({ kind: 'focus', index: 0 });
            expect(treeKeyAction(key('End'), rows, 0)).toEqual({ kind: 'focus', index: 4 });
        });

        it('open and close folders, or go to the first sub-folder and to the parent', () => {
            const closed = treeRows(state(), ROOT);
            expect(treeKeyAction(key('ArrowRight'), closed, 1)).toEqual({ kind: 'expand', path: 'a' });
            expect(treeKeyAction(key('ArrowRight'), rows, 1)).toEqual({ kind: 'focus', index: 2 });
            expect(treeKeyAction(key('ArrowLeft'), rows, 1)).toEqual({ kind: 'collapse', path: 'a' });
            expect(treeKeyAction(key('ArrowLeft'), rows, 2)).toEqual({ kind: 'focus', index: 1 });
            expect(treeKeyAction(key('ArrowRight'), rows, 4)).toBeNull();
        });

        it('list the folder with Enter, and leave the keys with Ctrl or Alt to the page', () => {
            expect(treeKeyAction(key('Enter'), rows, 2)).toEqual({ kind: 'show', path: 'a/x' });
            expect(treeKeyAction(key('ArrowDown', { ctrlKey: true }), rows, 2)).toBeNull();
            expect(treeKeyAction(key('ArrowUp', { altKey: true }), rows, 2)).toBeNull();
        });
    });
});

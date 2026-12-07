import { LibraryItem } from '../core/models/models';

/** A move in a collection's order: the files moved, and the file they go before (null: the end). */
export interface CollectionMove {
    paths: string[];
    before: string | null;
}

/** `items` with those at `paths` taken out and put, in their order, before `before` (null: at the end). */
export function moveBlock(
    items: readonly LibraryItem[],
    paths: readonly string[],
    before: string | null,
): LibraryItem[] {
    const moving = new Set(paths);
    const block = items.filter((item) => moving.has(item.path));
    const others = items.filter((item) => !moving.has(item.path));
    const at = before === null ? -1 : others.findIndex((item) => item.path === before);
    if (at < 0) return [...others, ...block];
    return [...others.slice(0, at), ...block, ...others.slice(at)];
}

/**
 * Move up: the files at `paths` (in listing order) go before the file listed just before the first of them; null when
 * they are first already.
 */
export function moveUp(items: readonly LibraryItem[], paths: readonly string[]): CollectionMove | null {
    const moving = new Set(paths);
    const first = items.findIndex((item) => moving.has(item.path));
    const previous = items
        .slice(0, Math.max(first, 0))
        .filter((item) => !moving.has(item.path))
        .at(-1);
    return first < 0 || !previous ? null : { paths: inOrder(items, moving), before: previous.path };
}

/**
 * Move down: the files at `paths` go after the file listed just after the last of them; null when they are last
 * already. `more`: files after those loaded, so the end is not the end.
 */
export function moveDown(items: readonly LibraryItem[], paths: readonly string[], more = false): CollectionMove | null {
    const moving = new Set(paths);
    const last = items.reduce((found, item, i) => (moving.has(item.path) ? i : found), -1);
    if (last < 0) return null;
    const after = items.slice(last + 1).filter((item) => !moving.has(item.path));
    if (!after.length) return null;
    // Before the file that follows the next one; at the end when the next one is the last (and nothing comes after).
    const before = after[1]?.path ?? null;
    return before === null && more ? null : { paths: inOrder(items, moving), before };
}

function inOrder(items: readonly LibraryItem[], moving: ReadonlySet<string>): string[] {
    return items.filter((item) => moving.has(item.path)).map((item) => item.path);
}

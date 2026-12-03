import { parentPath } from '../core/paths';
import { LibraryItem } from '../core/models/models';
import { FileTags, TagDetails, TagScope, TagSummary } from '../core/models/tag.models';
import { LibraryRoute } from './library-route';

/** A change to a listed item: the item itself when it has nothing to change. */
export type ItemChange = (item: LibraryItem) => LibraryItem;

/** The files tagged get their new tags; tagging indexes the files it changes. */
export function fileTagsChange(files: FileTags[]): ItemChange {
    const byPath = new Map(files.map((file) => [file.path, file.tags]));
    return (item) =>
        byPath.has(item.path)
            ? { ...item, tags: byPath.get(item.path), indexed: item.indexed === false || item.indexed }
            : item;
}

/** The files bearing the edited `tag` show it as it is now. */
export function tagChangedChange(tag: TagDetails): ItemChange {
    const summary: TagSummary = {
        id: tag.id,
        name: tag.name,
        displayName: tag.displayName,
        color: tag.color,
        isCategory: tag.isCategory,
        isHidden: tag.isHidden,
    };
    // The display name of tags disambiguated by this one may change too: their chips are refreshed on next load.
    return (item) =>
        item.tags?.some((t) => t.id === tag.id)
            ? { ...item, tags: item.tags.map((t) => (t.id === tag.id ? summary : t)) }
            : item;
}

/** The deleted tag `id` leaves the files. */
export function tagDeletedChange(id: number): ItemChange {
    return (item) =>
        item.tags?.some((t) => t.id === id) ? { ...item, tags: item.tags.filter((t) => t.id !== id) } : item;
}

/**
 * The listed files of `scope` (a folder, or the listing's own search) get the tag added or lose the one removed;
 * `route` is what is listed.
 */
export function scopeTagsChange(
    route: LibraryRoute,
    scope: TagScope,
    change: { add?: TagSummary; remove?: number },
): ItemChange {
    const inScope = scopeTest(route, scope);
    return (item) => {
        if (item.kind === 'directory' || !inScope(item)) return item;
        // A folder scope is indexed before it is tagged.
        if (item.indexed === false) item = { ...item, indexed: true };
        const tags = item.tags ?? [];
        const added = change.add;
        if (added && !tags.some((t) => t.id === added.id)) return { ...item, tags: [...tags, added] };
        if (change.remove !== undefined && tags.some((t) => t.id === change.remove))
            return { ...item, tags: tags.filter((t) => t.id !== change.remove) };
        return item;
    };
}

function scopeTest(route: LibraryRoute, scope: TagScope): (item: LibraryItem) => boolean {
    // A search scope is the listing's own search: every file listed is one of its matches.
    if (scope.query) return () => route.q.trim() === scope.query && route.path === scope.path;
    return (item) => {
        const folder = parentPath(item.path);
        return folder === scope.path || (scope.recursive && (scope.path === '' || folder.startsWith(`${scope.path}/`)));
    };
}

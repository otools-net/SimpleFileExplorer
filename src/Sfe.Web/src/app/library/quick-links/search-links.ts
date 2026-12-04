import { Params } from '@angular/router';
import { routeParams } from '../library-route';
import { QuickLink } from '../library.models';

/**
 * The query parameters of the listing page running the saved search `link`: its search, in its folder, in its order
 * (the library's, never a connection's).
 */
export function searchLinkParams(link: QuickLink): Params {
    return routeParams({
        c: null,
        path: link.path,
        q: link.query ?? '',
        sort: link.order?.field ?? '',
        desc: link.order?.descending ?? false,
    });
}

/** The hint of a saved search: what it searches, and where. */
export function searchLinkHint(link: QuickLink): string {
    const where = link.path ? `/${link.path}` : $localize`the whole library`;
    return link.exists
        ? $localize`Search for “${link.query}:query:” in ${where}:place:.`
        : $localize`This search looks in ${where}:place:, which is not there any more (moved, renamed or deleted).`;
}

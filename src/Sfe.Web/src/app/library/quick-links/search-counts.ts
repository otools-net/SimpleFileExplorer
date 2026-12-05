import { inject, Injectable } from '@angular/core';
import { Api } from '../../core/api/api.service';
import { QuickLink } from '../library.models';

/** How long a count stays good: the dashboard opened again soon after doesn't count every search again. */
export const COUNT_TTL_MS = 60_000;

/** A search to count: its folder (`''` for the whole library) and its query. */
export type SearchScope = Pick<QuickLink, 'path' | 'query'>;

/** The number of files a saved search finds: at most the server's cap, `capped` when there are more. */
export interface SearchCount {
    count: number;
    capped: boolean;
}

/**
 * The match counts of saved searches (the dashboard's Saved searches card) and of the Library health page's searches,
 * read through the search route's own capped count (its first page, of one file) and kept for `COUNT_TTL_MS`. The
 * sidebar never counts: one request per link would be too many.
 */
@Injectable({ providedIn: 'root' })
export class SearchCounts {
    private readonly api = inject(Api);
    private readonly cache = new Map<string, { at: number; count: Promise<SearchCount> }>();

    count(link: SearchScope): Promise<SearchCount> {
        const key = `${link.path}\n${link.query ?? ''}`;
        const cached = this.cache.get(key);
        if (cached && Date.now() - cached.at < COUNT_TTL_MS) return cached.count;
        const count = this.read(link);
        this.cache.set(key, { at: Date.now(), count });
        // A failed count is asked again next time.
        count.catch(() => this.cache.delete(key));
        return count;
    }

    private async read(link: SearchScope): Promise<SearchCount> {
        const page = await this.api.search({
            q: link.query ?? '',
            path: link.path,
            after: null,
            limit: 1,
            sort: 'path',
            desc: false,
        });
        return page.total != null
            ? { count: page.total, capped: Boolean(page.totalCapped) }
            : { count: page.items.length, capped: page.hasMore };
    }
}

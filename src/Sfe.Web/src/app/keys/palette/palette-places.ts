import { inject, Injectable, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Api } from '../../core/api/api.service';
import { ConfigService } from '../../core/config.service';
import { baseName, parentPath } from '../../core/paths';
import { Rights } from '../../core/rights';
import { routeParams } from '../../library/library-route';
import { QuickLink } from '../../library/library.models';
import { ListingStore } from '../../library/listing.store';
import { isSearchLink, QuickLinksService } from '../../library/quick-links/quick-links.service';
import { searchLinkHint, searchLinkParams } from '../../library/quick-links/search-links';
import { foldersOf, LOOKUP_MATCHES, lookupQuery } from './folder-lookup';
import { PALETTE_LIMITS, PaletteItem } from './palette-item';

/** How long the palette waits after the last letter typed before it asks the index for folders. */
const LOOKUP_DELAY_MS = 250;

/**
 * The places of the palette: the quick links (saved searches too), the folders of the files opened last, the folders
 * whose names hold the words typed (one capped search of the index, after a pause in the typing), and "Search for".
 */
@Injectable()
export class PalettePlaces {
    private readonly api = inject(Api);
    private readonly config = inject(ConfigService);
    private readonly quickLinks = inject(QuickLinksService);
    private readonly store = inject(ListingStore);
    private readonly router = inject(Router);

    /** The folders of the files opened last, once loaded. */
    readonly recent = signal<PaletteItem[]>([]);
    /** The folders found for the words typed. */
    readonly found = signal<PaletteItem[]>([]);
    private lookup: { timer: ReturnType<typeof setTimeout>; cancel: AbortController } | null = null;

    /** Loads the quick links (when no page did yet) and the recent folders. */
    load(): void {
        if (!this.quickLinks.loaded()) void this.quickLinks.load();
        if (this.config.can(Rights.recentFiles)) void this.loadRecent();
    }

    links(): PaletteItem[] {
        return this.quickLinks
            .links()
            .filter((link) => link.exists)
            .map((link) => this.linkItem(link));
    }

    /** The search of `query` as the last line: in the folder listed, else in the whole library. */
    searchFor(query: string): PaletteItem[] {
        const words = query.trim();
        if (!words || !this.config.can(Rights.browse)) return [];
        return [
            {
                kind: 'search',
                label: $localize`Search for “${words}:query:”`,
                icon: 'search',
                run: () => this.store.navigate({ q: words, all: false }),
            },
        ];
    }

    /** Asks the index for folders whose names hold `query`, after a pause; the answer goes in `found`. */
    lookUp(query: string): void {
        this.stop();
        this.found.set([]);
        const search = this.config.can(Rights.browse) ? lookupQuery(query) : null;
        if (search === null) return;
        const cancel = new AbortController();
        this.lookup = { cancel, timer: setTimeout(() => void this.ask(search, query, cancel.signal), LOOKUP_DELAY_MS) };
    }

    stop(): void {
        if (!this.lookup) return;
        clearTimeout(this.lookup.timer);
        this.lookup.cancel.abort();
        this.lookup = null;
    }

    private async ask(search: string, query: string, cancel: AbortSignal): Promise<void> {
        try {
            const ask = { q: search, path: '', after: null, limit: LOOKUP_MATCHES, sort: 'path' as const, desc: false };
            const results = await this.api.search(ask, cancel);
            const folders = foldersOf(
                results.items.map((item) => item.path),
                query,
                PALETTE_LIMITS.found,
            );
            if (!cancel.aborted) this.found.set(folders.map((path) => this.folderItem(path, 'found', 'folder')));
        } catch {
            // Nothing found then: the other lines stay.
        }
    }

    private async loadRecent(): Promise<void> {
        try {
            const files = await this.api.recentFiles();
            const folders = [...new Set(files.filter((file) => file.exists).map((file) => parentPath(file.path)))];
            this.recent.set(folders.map((path) => this.folderItem(path, 'recent', 'clock')));
        } catch {
            // Without recent folders, the palette still works.
        }
    }

    private linkItem(link: QuickLink): PaletteItem {
        if (isSearchLink(link)) {
            const params = searchLinkParams(link);
            return {
                kind: 'link',
                label: link.name,
                detail: searchLinkHint(link),
                icon: 'search',
                run: () => void this.router.navigate(['/'], { queryParams: params }),
            };
        }
        if (link.kind !== 'directory') {
            return {
                kind: 'link',
                label: link.name,
                detail: `/${link.path}`,
                icon: 'file',
                run: () => this.reveal(link),
            };
        }
        return this.folderItem(link.path, 'link', 'folder', link.name);
    }

    private folderItem(path: string, kind: PaletteItem['kind'], icon: string, name?: string): PaletteItem {
        return {
            kind,
            label: name ?? (baseName(path) || $localize`Top of the library`),
            detail: `/${path}`,
            icon,
            run: () => void this.router.navigate(['/'], { queryParams: folderParams(path) }),
        };
    }

    private reveal(link: QuickLink): void {
        this.store.reveal(link.path, null, true);
    }
}

function folderParams(path: string): ReturnType<typeof routeParams> {
    return routeParams({ c: null, path, q: '', sort: '', desc: false });
}

import { inject, Injectable } from '@angular/core';
import { ConfigService } from '../core/config.service';
import { copyText } from '../core/copy-path.service';
import { ToastService } from '../core/feedback/toast.service';
import { MenuEntry } from '../menus/context-menu';
import { ShareCommands } from '../sharing/share-commands';
import { Dialogs } from './dialogs.service';
import { routeParams } from './library-route';
import { ListingStore } from './listing.store';
import { saveSearchEntry } from './quick-links/save-search';
import { SearchScopeMenu } from './topbar/search-scope-menu';

/**
 * The entries of FolderMenu that only a search has: where to search, the filters, and saving, sharing or copying the
 * search's address.
 */
@Injectable({ providedIn: 'root' })
export class SearchPageMenu {
    private readonly store = inject(ListingStore);
    private readonly dialogs = inject(Dialogs);
    private readonly config = inject(ConfigService);
    private readonly toasts = inject(ToastService);
    private readonly scopeMenu = inject(SearchScopeMenu);
    private readonly sharing = inject(ShareCommands);

    /** The entries after Tag the results, in their order. */
    entries(): MenuEntry[] {
        const entries: MenuEntry[] = [];
        const searchIn = this.scopeMenu.entry();
        if (searchIn) entries.push({ ...searchIn, group: 'organise' });
        // The filter panel's own button gives way to others on narrow phones.
        if (this.dialogs.searchFilters())
            entries.push({
                id: 'filters',
                label: $localize`Filters…`,
                icon: 'filter',
                title: $localize`Filter this search by type, date, size, tags and more, and count what it finds.`,
                run: () => this.dialogs.searchFilters()?.open(),
                group: 'organise',
            });
        const href = this.store.pageUrl(routeParams(this.store.route()));
        entries.push(...saveSearchEntry(this.store.route(), this.config, this.dialogs));
        entries.push(...this.sharing.searchEntry(this.store.route().q, this.store.route().path));
        entries.push({
            id: 'copyLink',
            label: $localize`Copy link`,
            icon: 'copy',
            title: $localize`Copy the address of this search.`,
            run: () => void this.copyLink(href),
            group: 'save',
        });
        return entries;
    }

    private async copyLink(href: string): Promise<void> {
        try {
            await copyText(new URL(href, document.baseURI).href);
            this.toasts.show($localize`Link copied.`);
        } catch {
            this.toasts.show($localize`Could not copy the link.`, { level: 'error' });
        }
    }
}

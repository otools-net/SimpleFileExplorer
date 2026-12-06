import { inject, Injectable } from '@angular/core';
import { ConfigService } from '../../core/config.service';
import { Rights } from '../../core/rights';
import { MenuEntry } from '../../menus/context-menu';
import { Dialogs } from '../dialogs.service';
import { QuickLink } from '../library.models';
import { ListingStore } from '../listing.store';
import { SidebarService } from '../sidebar/sidebar.service';
import { searchLinkParams } from './search-links';
import { ShareCommands } from '../../sharing/share-commands';

/**
 * The entries of a saved search's menu in the quick links (QuickLinkMenu adds moving and removing): run it, here or in
 * a new tab, rename it, and tag every file that it finds.
 */
@Injectable({ providedIn: 'root' })
export class SearchLinkMenu {
    private readonly store = inject(ListingStore);
    private readonly sidebar = inject(SidebarService);
    private readonly dialogs = inject(Dialogs);
    private readonly config = inject(ConfigService);
    private readonly sharing = inject(ShareCommands);

    entries(link: QuickLink): MenuEntry[] {
        const params = searchLinkParams(link);
        const entries: MenuEntry[] = [];
        if (link.exists)
            entries.push(
                {
                    id: 'open',
                    label: $localize`Search`,
                    icon: 'search',
                    title: $localize`List the files that “${link.name}:name:” finds.`,
                    run: () => {
                        this.sidebar.closeIfOverlay();
                        this.store.navigate({ c: null, all: false, ...this.routeOf(link) });
                    },
                },
                {
                    id: 'newTab',
                    label: $localize`Open in new tab`,
                    icon: 'external',
                    title: $localize`List the files that “${link.name}:name:” finds, in a tab of its own.`,
                    href: this.store.pageUrl(params),
                    newTab: true,
                },
            );
        if (this.dialogs.searchLink())
            entries.push({
                id: 'rename',
                label: $localize`Rename…`,
                icon: 'edit',
                title: $localize`Give the search “${link.name}:name:” another name.`,
                run: () => this.dialogs.searchLink()?.rename(link),
            });
        if (link.exists && this.canTag())
            entries.push({
                id: 'tagMatches',
                label: $localize`Tag every match…`,
                icon: 'tag',
                title: $localize`Add a tag to every file that “${link.name}:name:” finds, or remove one from them.`,
                run: () =>
                    this.dialogs.scopeTags()?.open({ path: link.path, recursive: false, query: link.query ?? null }),
            });
        if (link.exists) entries.push(...this.sharing.searchEntry(link.query ?? '', link.path, link.name));
        return entries;
    }

    /** Tagging the matches: in the library (not while a connection is listed), with the right to tag. */
    private canTag(): boolean {
        return Boolean(this.dialogs.scopeTags()) && !this.config.place() && this.config.rights().has(Rights.assignTags);
    }

    private routeOf(link: QuickLink) {
        return {
            path: link.path,
            q: link.query ?? '',
            sort: link.order?.field ?? '',
            desc: link.order?.descending ?? false,
        } as const;
    }
}

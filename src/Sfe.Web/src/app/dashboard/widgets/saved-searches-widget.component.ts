import { ChangeDetectionStrategy, Component, effect, inject, OnInit, signal, untracked } from '@angular/core';
import { RouterLink } from '@angular/router';
import { icu } from '../../core/i18n/icu';
import { QuickLink } from '../../library/library.models';
import { QuickLinksService } from '../../library/quick-links/quick-links.service';
import { SearchCount, SearchCounts } from '../../library/quick-links/search-counts';
import { searchLinkHint, searchLinkParams } from '../../library/quick-links/search-links';
import { IconComponent } from '../../shared/icon.component';

/**
 * The dashboard's Saved searches: the searches kept in the quick links, each with the number of files that it finds
 * (counted by the server up to its cap, "10,000+" above it; kept a minute by `SearchCounts`). A search opens its
 * results.
 */
@Component({
    selector: 'sfe-saved-searches-widget',
    imports: [RouterLink, IconComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'saved-searches-widget' },
    template: `
        <ul class="quick-link-list">
            @for (link of links.searches(); track link.id) {
                <li class="quick-link" [class.missing]="!link.exists" [attr.data-saved-search]="link.id">
                    <a class="quick-link-target" routerLink="/" [queryParams]="params(link)" [title]="hint(link)">
                        <svg sfeIcon="search"></svg><span class="quick-link-name">{{ link.name }}</span>
                        @if (counts()[link.id!]; as count) {
                            <span class="saved-search-count" [title]="countTitle(count)">{{ countText(count) }}</span>
                        }
                    </a>
                </li>
            }
        </ul>
        @if (links.loaded() && !links.searches().length) {
            <p class="dashboard-card-note" i18n>No saved searches yet. Search for something, then choose Save this
            search to keep it here.</p>
        }
    `,
})
export class SavedSearchesWidgetComponent implements OnInit {
    protected readonly links = inject(QuickLinksService);
    private readonly searchCounts = inject(SearchCounts);

    /** The counts read so far, by link id; a search whose folder is gone, or whose count failed, has none. */
    protected readonly counts = signal<Record<number, SearchCount>>({});
    protected readonly params = searchLinkParams;
    protected readonly hint = searchLinkHint;

    constructor() {
        effect(() => {
            const searches = this.links.searches();
            untracked(() => searches.filter((link) => link.exists).forEach((link) => void this.countOf(link)));
        });
    }

    ngOnInit(): void {
        void this.links.load();
    }

    protected countText(count: SearchCount): string {
        return `${count.count.toLocaleString()}${count.capped ? '+' : ''}`;
    }

    protected countTitle(count: SearchCount): string {
        return count.capped
            ? icu($localize`{count, plural, one {# file or more found} other {# files or more found}}.`, {
                  count: count.count,
              })
            : icu($localize`{count, plural, one {# file found} other {# files found}}.`, { count: count.count });
    }

    private async countOf(link: QuickLink): Promise<void> {
        const id = link.id;
        if (id == null) return;
        try {
            const count = await this.searchCounts.count(link);
            this.counts.update((counts) => ({ ...counts, [id]: count }));
        } catch {
            // No count: the link still opens the search, which says what went wrong.
        }
    }
}

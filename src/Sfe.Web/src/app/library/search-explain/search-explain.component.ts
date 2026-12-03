import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, Injectable, signal } from '@angular/core';
import { ConfigService } from '../../core/config.service';
import { readPreference, writePreference } from '../../core/browser/preferences';
import { IconComponent } from '../../shared/icon.component';
import { ListingStore } from '../listing.store';
import { explain } from './search-explain';

const PREFERENCE = 'sfe.searchExplain';

/**
 * What the search box holds, as typed (the route only changes once the search runs), and whether its explanation
 * is open (remembered per browser).
 */
@Injectable({ providedIn: 'root' })
export class SearchBoxState {
    private readonly config = inject(ConfigService);

    readonly text = signal('');
    readonly explainOpen = signal(readPreference(PREFERENCE) === 'open');
    /** The explain button shows while the box has a query and the feature is on (`config.searchExplain`). */
    readonly canExplain = computed(() => Boolean(this.config.config()?.searchExplain && this.text().trim()));

    setExplainOpen(open: boolean): void {
        this.explainOpen.set(open);
        writePreference(PREFERENCE, open ? 'open' : 'closed');
    }
}

/** The "explain" panel: the query in the search box put into words, updated as it is typed. */
@Component({
    selector: 'sfe-search-explain',
    imports: [IconComponent, NgTemplateOutlet],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'search-explain', role: 'note', '[attr.aria-label]': 'label' },
    templateUrl: './search-explain.component.html',
})
export class SearchExplainComponent {
    protected readonly search = inject(SearchBoxState);
    private readonly store = inject(ListingStore);
    protected readonly label = $localize`This search in words`;

    protected readonly explanation = computed(() => explain(this.search.text(), this.store.route().path));
}

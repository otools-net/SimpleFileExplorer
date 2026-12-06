import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { IconComponent } from '../../shared/icon.component';
import { ListingStore } from '../listing.store';
import { SearchBoxState } from './search-box-state';
import { explain } from './search-explain';

/**
 * The "explain" panel: the query in the search box put into words, updated as it is typed. The location bar shows it
 * in a `@defer` block: it and `explain` stay out of the first download (agents/docs/development/bundle-size.md).
 */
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

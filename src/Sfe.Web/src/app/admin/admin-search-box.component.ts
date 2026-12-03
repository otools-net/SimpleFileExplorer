import { ChangeDetectionStrategy, Component, computed, model, output } from '@angular/core';
import { valueOf } from '../shared/events';
import { IconComponent } from '../shared/icon.component';
import { searchWords } from './admin-search';

/**
 * The search box of the administration page: its text (`query`, two-way), Esc to empty it and Enter to open the first
 * result (`openFirst`, the page's). Placed on the search area itself (`div[sfeAdminSearchBox]`), which keeps its own
 * attributes in the page's template.
 */
@Component({
    selector: 'div[sfeAdminSearchBox]',
    imports: [IconComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    templateUrl: './admin-search-box.component.html',
})
export class AdminSearchBoxComponent {
    readonly query = model.required<string>();
    /** Enter was pressed: the page opens the first result. */
    readonly openFirst = output<void>();

    protected readonly boxTitle = $localize`Find the settings and pages whose name or description has these words \
(Enter opens the first one, Esc clears the box)`;
    protected readonly valueOf = valueOf;

    protected readonly searching = computed(() => searchWords(this.query()).length > 0);

    /** Enter opens the first result, Escape empties the box. */
    protected onKeydown(event: KeyboardEvent): void {
        if (event.key === 'Escape' && this.query()) {
            event.preventDefault();
            this.query.set('');
        } else if (event.key === 'Enter') {
            event.preventDefault();
            this.openFirst.emit();
        }
    }

    protected clear(box: HTMLInputElement): void {
        this.query.set('');
        box.focus();
    }
}

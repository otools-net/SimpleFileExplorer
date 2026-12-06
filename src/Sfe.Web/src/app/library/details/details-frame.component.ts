import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { DetailsPanelComponent } from './details-panel.component';
import { DetailsPanel } from './details-panel.service';

/**
 * Where the details panel goes, on the right of the listing page: the frame takes the width kept for this browser at
 * once, so the listing doesn't move when the panel's chunk arrives. Eager and small; its host is `display: contents`,
 * so the frame is a column of the page's layout.
 */
@Component({
    selector: 'sfe-details-frame',
    imports: [DetailsPanelComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    template: `
        @if (details.shown()) {
            <aside
                class="details-panel"
                id="details-panel"
                aria-label="Details"
                i18n-aria-label
                [style.width.px]="details.width()"
            >
                @defer (on immediate) {
                    <sfe-details-panel />
                } @placeholder {
                    <div></div>
                }
            </aside>
        }
    `,
})
export class DetailsFrameComponent {
    protected readonly details = inject(DetailsPanel);
}

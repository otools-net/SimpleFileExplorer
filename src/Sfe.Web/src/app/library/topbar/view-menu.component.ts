import { ChangeDetectionStrategy, Component, computed, ElementRef, inject, viewChild } from '@angular/core';
import { IconComponent } from '../../shared/icon.component';
import { DetailsPanel } from '../details/details-panel.service';
import { TileSizeComponent } from '../items/tile-size.component';
import { ListingStore, View } from '../listing.store';
import { Popovers } from './popovers.service';

const VIEW_BUTTONS: { view: View; icon: string; label: string; title: string }[] = [
    { view: 'grid', icon: 'grid', label: $localize`Grid`, title: $localize`Show the items as a grid of tiles.` },
    { view: 'list', icon: 'list', label: $localize`List`, title: $localize`Show the items as a list, one per line.` },
    {
        view: 'single',
        icon: 'rows',
        label: $localize`One per row`,
        title: $localize`Show one item per row, with large previews.`,
    },
    {
        view: 'timeline',
        icon: 'calendar',
        label: $localize`Timeline`,
        title: $localize`Show the pictures and videos of this folder and its subfolders by the date they were taken.`,
    },
];

/**
 * The top bar's View button and its panel (top-bar.md): everything about how the listing looks, in one place. The
 * layout (grid, list, one per row, timeline), the tiles' size and shape in the grid views, and the details panel. The
 * button shows the current layout's icon.
 */
@Component({
    selector: 'sfe-view-menu',
    imports: [IconComponent, TileSizeComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'view-menu', '(document:keydown.escape)': 'escape()' },
    template: `
        <button
            #button
            type="button"
            class="button view-button"
            aria-controls="view-panel"
            aria-haspopup="dialog"
            [attr.aria-expanded]="isOpen()"
            title="Choose how the items are shown: the layout, the size of the tiles and the details panel."
            i18n-title
            (click)="popovers.toggle('view')"
        >
            <svg [sfeIcon]="current().icon"></svg>
            <span class="view-button-label" i18n="how the listing is shown">View</span>
            <svg sfeIcon="chevron-down" class="view-button-chevron"></svg>
        </button>
        <div
            class="popover view-panel"
            id="view-panel"
            role="dialog"
            aria-label="View"
            i18n-aria-label="how the listing is shown"
            [hidden]="!isOpen()"
        >
            <p class="view-panel-caption" i18n>Layout</p>
            <div class="view-layouts" role="group" aria-label="Layout" i18n-aria-label>
                @for (button of views; track button.view) {
                    <button
                        type="button"
                        class="view-layout"
                        [attr.aria-pressed]="store.view() === button.view"
                        [attr.data-view]="button.view"
                        [title]="button.title"
                        (click)="store.setView(button.view)"
                    >
                        <svg [sfeIcon]="button.icon"></svg>
                        <span>{{ button.label }}</span>
                    </button>
                }
            </div>
            @if (tileSized()) {
                <p class="view-panel-caption" i18n>Tile size</p>
                <sfe-tile-size class="in-panel" />
            }
            @if (details.available()) {
                <hr />
                <label class="view-switch" [title]="details.open() ? hideDetails : showDetails">
                    <svg sfeIcon="info"></svg>
                    <span i18n>Details panel</span>
                    <input
                        type="checkbox"
                        role="switch"
                        class="details-toggle"
                        [checked]="details.open()"
                        (change)="details.toggle()"
                    />
                </label>
            }
        </div>
    `,
})
export class ViewMenuComponent {
    protected readonly store = inject(ListingStore);
    protected readonly details = inject(DetailsPanel);
    protected readonly popovers = inject(Popovers);

    protected readonly views = VIEW_BUTTONS;
    protected readonly isOpen = computed(() => this.popovers.open() === 'view');
    protected readonly current = computed(
        () => VIEW_BUTTONS.find((button) => button.view === this.store.view()) ?? VIEW_BUTTONS[0],
    );
    /** The grid views have tiles to size (`TileSizeComponent`); the list and one-per-row views don't. */
    protected readonly tileSized = computed(() => this.store.view() === 'grid' || this.store.timeline());
    private readonly button = viewChild.required<ElementRef<HTMLButtonElement>>('button');
    protected readonly hideDetails = $localize`Hide the details panel (I).`;
    protected readonly showDetails = $localize`Show the details of the selected item in a panel on the right (I).`;

    /** Escape closes the panel and gives the focus back to its button. */
    protected escape(): void {
        if (!this.isOpen()) return;
        this.popovers.close();
        this.button().nativeElement.focus();
    }
}

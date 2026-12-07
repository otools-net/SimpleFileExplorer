import { ChangeDetectionStrategy, Component, computed, inject, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { NotificationsComponent } from '../../notifications/notifications.component';
import { IconComponent } from '../../shared/icon.component';
import { ListingStore, View, VIEWS } from '../listing.store';
import { SidebarService } from '../sidebar/sidebar.service';
import { TileSizeComponent } from '../items/tile-size.component';
import { DetailsPanel } from '../details/details-panel.service';
import { MainMenuComponent } from './main-menu.component';
import { Popovers } from './popovers.service';
import { SearchBoxComponent } from './search-box.component';
import { BrandMarkComponent } from '../../core/branding/brand-mark.component';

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
 * The bar at the top: sidebar toggle, library root, search, tile size, layout switch, the notifications and the ⋮ menu.
 */
@Component({
    selector: 'header[sfeTopbar]',
    imports: [
        IconComponent,
        RouterLink,
        SearchBoxComponent,
        NotificationsComponent,
        MainMenuComponent,
        TileSizeComponent,
        BrandMarkComponent,
    ],
    changeDetection: ChangeDetectionStrategy.OnPush,
    // A press, not a click: iOS sends no click for a tap on what isn't clickable (the page's text, an empty area).
    host: { class: 'topbar', '(document:pointerdown)': 'closePopovers($event)' },
    templateUrl: './topbar.component.html',
})
export class TopbarComponent {
    protected readonly store = inject(ListingStore);
    protected readonly sidebar = inject(SidebarService);
    protected readonly details = inject(DetailsPanel);
    private readonly popovers = inject(Popovers);

    readonly searchBox = viewChild.required(SearchBoxComponent);

    protected readonly views = VIEW_BUTTONS;
    /** The grid views have tiles to size (`TileSizeComponent`); the list and one-per-row views don't. */
    protected readonly tileSized = computed(() => this.store.view() === 'grid' || this.store.timeline());
    protected readonly hideSidebar = $localize`Hide the sidebar: quick links and tags.`;
    protected readonly showSidebar = $localize`Show the sidebar: quick links and tags.`;
    protected readonly hideDetails = $localize`Hide the details panel (I).`;
    protected readonly showDetails = $localize`Show the details of the selected item in a panel on the right (I).`;

    protected switchView(view: View): void {
        // On narrow screens only the active button is shown: pressing it moves on to the next layout.
        if (view === this.store.view()) view = VIEWS[(VIEWS.indexOf(view) + 1) % VIEWS.length];
        this.store.setView(view);
    }

    /** A click outside the popovers and the buttons opening them closes them. */
    protected closePopovers(event: PointerEvent): void {
        if (!(event.target as Element).closest?.('.popover, [aria-expanded]')) this.popovers.close();
    }
}

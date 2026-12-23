import { ChangeDetectionStrategy, Component, inject, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { NotificationsComponent } from '../../notifications/notifications.component';
import { IconComponent } from '../../shared/icon.component';
import { ListingStore } from '../listing.store';
import { SidebarService } from '../sidebar/sidebar.service';
import { MainMenuComponent } from './main-menu.component';
import { Popovers } from './popovers.service';
import { SearchBoxComponent } from './search-box.component';
import { ViewMenuComponent } from './view-menu.component';
import { BrandMarkComponent } from '../../core/branding/brand-mark.component';

/**
 * The bar at the top (top-bar.md): the sidebar toggle, the library's root, the search, the View button (layout, tile
 * size, details panel), the notifications and the ⋮ menu. Five controls around the search.
 */
@Component({
    selector: 'header[sfeTopbar]',
    imports: [
        IconComponent,
        RouterLink,
        SearchBoxComponent,
        NotificationsComponent,
        MainMenuComponent,
        ViewMenuComponent,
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
    private readonly popovers = inject(Popovers);

    readonly searchBox = viewChild.required(SearchBoxComponent);

    protected readonly hideSidebar = $localize`Hide the sidebar: quick links and tags.`;
    protected readonly showSidebar = $localize`Show the sidebar: quick links and tags.`;

    /** A click outside the popovers and the buttons opening them closes them. */
    protected closePopovers(event: PointerEvent): void {
        if (!(event.target as Element).closest?.('.popover, [aria-expanded]')) this.popovers.close();
    }
}

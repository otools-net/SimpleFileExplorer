import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { IconComponent } from '../../shared/icon.component';
import { routeParams } from '../library-route';
import { ListingStore } from '../listing.store';
import { FAVOURITES_QUERY } from './file-mark.models';
import { FileMarks } from './file-marks.service';

/**
 * The sidebar's Favourites, under Home: the search of the account's favourites (`fav:yes`) across the library. Shown
 * to accounts that keep favourites (`account.favourites`), in the library only.
 */
@Component({
    selector: 'section[sfeFavouritesLink]',
    imports: [IconComponent, RouterLink],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'sidebar-section favourites-link', '[attr.aria-label]': 'label', '[hidden]': '!marks.enabled()' },
    template: `
        <ul class="quick-link-list">
            <li class="quick-link" [class.current]="current()">
                <a
                    class="quick-link-target"
                    routerLink="/"
                    [queryParams]="params"
                    draggable="false"
                    [attr.aria-current]="current() ? 'page' : null"
                    title="Search the whole library for your favourite files (fav:yes)."
                    i18n-title
                >
                    <svg sfeIcon="heart"></svg><span class="quick-link-name" i18n>My favourites</span>
                </a>
            </li>
        </ul>
    `,
})
export class FavouritesLinkComponent {
    protected readonly marks = inject(FileMarks);
    private readonly store = inject(ListingStore);

    protected readonly label = $localize`My favourites`;
    protected readonly params = routeParams({ c: null, path: '', q: FAVOURITES_QUERY, sort: '', desc: false });
    protected readonly current = computed(() => {
        const route = this.store.route();
        return !route.c && !route.all && route.path === '' && route.q.trim() === FAVOURITES_QUERY;
    });
}

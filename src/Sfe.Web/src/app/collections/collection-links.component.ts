import { ChangeDetectionStrategy, Component, computed, effect, inject, untracked } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ConfigService } from '../core/config.service';
import { Rights } from '../core/rights';
import { Dialogs } from '../library/dialogs.service';
import { collectionParams } from '../library/library-route';
import { ListingStore } from '../library/listing.store';
import { SidebarService } from '../library/sidebar/sidebar.service';
import { IconComponent } from '../shared/icon.component';
import { CollectionView } from './collection.models';
import { CollectionState } from './collection-state';

/**
 * The sidebar's Collections (collections.md): the account's own collections, then those that others share with the
 * space, each a link to its page; New collection… for those who may make some. A chunk of its own.
 */
@Component({
    selector: 'section[sfeCollectionLinks]',
    imports: [IconComponent, RouterLink],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'sidebar-section collection-links', '[hidden]': 'hidden()' },
    template: `
        <div class="sidebar-heading">
            <h2 i18n>Collections</h2>
            @if (state.canMake()) {
                <button
                    type="button"
                    class="icon-button ghost small collection-new"
                    aria-label="New collection"
                    i18n-aria-label
                    title="Make a new, empty collection. You can also add files to a new collection from their menu."
                    i18n-title
                    [disabled]="!dialogs.collection()"
                    (click)="dialogs.collection()?.create()"
                >
                    <svg sfeIcon="plus"></svg>
                </button>
            }
        </div>
        <ul class="quick-link-list">
            @for (collection of state.list() ?? []; track collection.id) {
                <li class="quick-link" [class.current]="isCurrent(collection)">
                    <a
                        class="quick-link-target"
                        routerLink="/"
                        [queryParams]="params(collection)"
                        draggable="false"
                        [attr.aria-current]="isCurrent(collection) ? 'page' : null"
                        [title]="hint(collection)"
                        (click)="sidebar.closeIfOverlay()"
                    >
                        <svg sfeIcon="album"></svg><span class="quick-link-name">{{ collection.name }}</span>
                        @if (collection.shared) {
                            <svg sfeIcon="group" class="collection-shared-mark"></svg>
                        }
                    </a>
                </li>
            } @empty {
                @if (state.list()) {
                    <li class="sidebar-empty" i18n>
                        No collections yet. Right-click a file and choose Add to collection.
                    </li>
                }
            }
        </ul>
    `,
})
export class CollectionLinksComponent {
    protected readonly state = inject(CollectionState);
    protected readonly dialogs = inject(Dialogs);
    protected readonly sidebar = inject(SidebarService);
    private readonly store = inject(ListingStore);
    private readonly config = inject(ConfigService);

    /** Nothing to show: no collection to see, and none to make. */
    protected readonly hidden = computed(
        () => !this.config.can(Rights.browse) || (!this.state.canMake() && !this.state.list()?.length),
    );

    constructor() {
        // Read again in another space, or after signing in as someone else.
        effect(() => {
            this.config.config();
            untracked(() => void this.state.reload());
        });
    }

    protected params(collection: CollectionView) {
        return collectionParams(collection.id);
    }

    protected isCurrent(collection: CollectionView): boolean {
        return this.store.route().col === collection.id;
    }

    protected hint(collection: CollectionView): string {
        if (!collection.mine)
            return collection.owner
                ? $localize`Show the collection “${collection.name}:name:”, which ${collection.owner}:owner: shares.`
                : $localize`Show the collection “${collection.name}:name:”, which is shared with this space.`;
        return collection.shared
            ? $localize`Show your collection “${collection.name}:name:”, which everyone in this space sees.`
            : $localize`Show your collection “${collection.name}:name:”, which only you see.`;
    }
}

import {
    ChangeDetectionStrategy,
    Component,
    DestroyRef,
    effect,
    inject,
    OnInit,
    signal,
    viewChild,
} from '@angular/core';
import { Title } from '@angular/platform-browser';
import { redirected } from '../core/api/api.service';
import { ConfigService } from '../core/config.service';
import { takeStartConfig } from '../dashboard/start-page';
import { baseName } from '../core/paths';
import { ThemeService } from '../core/browser/theme.service';
import { usePageMenu } from '../menus/context-menu';
import { FolderMenu } from './folder-menu';
import { OperationsPanelComponent } from '../files/transfers/operations-panel.component';
import { ChangeFeed } from './change-feed.service';
import { EmptyStateComponent } from '../shared/empty-state.component';
import { ListingComponent } from './items/listing.component';
import { TimelineComponent } from './timeline/timeline.component';
import { initialHistoryState, readRestoreState } from './library-route';
import { LibraryPageKeys } from './library-page-keys';
import { ListingNavigation } from './listing-navigation';
import { ListingStore } from './listing.store';
import { enterPlace } from './connection-pages';
import { LocationComponent } from './location/location.component';
import { LocationStripComponent } from './location/location-strip.component';
import { ScanPanelComponent } from './scan/scan-panel.component';
import { SelectionBarComponent } from './selection-bar.component';
import { SidebarComponent } from './sidebar/sidebar.component';
import { SidebarService } from './sidebar/sidebar.service';
import { ListingDialogsComponent } from './listing-dialogs.component';
import { TopbarComponent } from './topbar/topbar.component';
import { ViewerComponent } from './viewer/viewer.component';
import { DetailsFrameComponent } from './details/details-frame.component';
import { CollectionHeadComponent } from '../collections/collection-head.component';
import { CollectionState } from '../collections/collection-state';

/** Whether the page was shown before (see ngOnInit). */
let created = false;

/**
 * The listing page: a folder of the library, a search (`?path=&q=&sort=&desc=1`) or a collection (`?col=`), with
 * the tag sidebar, the viewer and the dialogs. Loads the configuration first; a navigation loads the listing of its
 * route.
 */
@Component({
    selector: 'sfe-library-page',
    imports: [
        TopbarComponent,
        ScanPanelComponent,
        SidebarComponent,
        LocationComponent,
        LocationStripComponent,
        ListingComponent,
        TimelineComponent,
        SelectionBarComponent,
        EmptyStateComponent,
        ViewerComponent,
        ListingDialogsComponent,
        OperationsPanelComponent,
        DetailsFrameComponent,
        CollectionHeadComponent,
    ],
    providers: [LibraryPageKeys, ListingNavigation],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: {
        '[class.searching]': 'store.searching()',
        '[class.selecting]': 'store.selection().size > 0',
        '[class.sidebar-collapsed]': '!sidebar.open()',
        '(document:keydown)': 'onKeydown($event)',
    },
    templateUrl: './library-page.component.html',
})
export class LibraryPageComponent implements OnInit {
    protected readonly store = inject(ListingStore);
    protected readonly sidebar = inject(SidebarService);
    private readonly config = inject(ConfigService);
    private readonly theme = inject(ThemeService);
    private readonly changes = inject(ChangeFeed);
    private readonly keys = inject(LibraryPageKeys);
    private readonly navigation = inject(ListingNavigation);
    private readonly destroyRef = inject(DestroyRef);
    private readonly topbar = viewChild(TopbarComponent);

    protected readonly ready = signal(false);
    protected readonly unreachable = signal<string | null>(null);

    constructor() {
        const title = inject(Title);
        // A right click on the background, or on what has no menu of its own: the folder listed, or the search.
        usePageMenu(inject(FolderMenu).target());
        const collection = inject(CollectionState).current;
        effect(() => {
            const { path, q, col } = this.store.route();
            const config = this.config.config();
            const name = col ? (collection()?.name ?? '') : q ? `“${q}”` : baseName(path) || config?.rootName;
            if (config) title.setTitle(`${name} – SFE`);
        });
    }

    async ngOnInit(): Promise<void> {
        // Created again when coming back from another page (the administration page): its history entry says what was
        // loaded and where it was scrolled. The first time, the router has already replaced the entry's state.
        const restore = created ? readRestoreState(history.state) : initialHistoryState;
        created = true;
        try {
            // Just loaded by the start page's guard when the app opened here.
            if (!takeStartConfig()) await this.config.load();
        } catch (error) {
            // Not signed in, or the server is not set up: the sign-in or setup page opens instead.
            if (!redirected(error)) this.unreachable.set((error as Error).message);
            return;
        }
        this.theme.setDefault(this.config.value.theme);
        history.scrollRestoration = 'manual';
        this.navigation.start();
        this.ready.set(true);
        void this.store.load(restore);
        // Folders changed elsewhere are listed again; the feed closes when leaving the page.
        this.changes.start();
        this.destroyRef.onDestroy(() => {
            this.changes.stop();
            // Other pages show the library's files.
            enterPlace(this.config, null);
        });
    }

    protected onKeydown(event: KeyboardEvent): void {
        this.keys.onKeydown(event, () => this.topbar()?.searchBox().focus());
    }
}

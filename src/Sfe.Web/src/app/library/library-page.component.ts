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
import { ActivatedRoute, NavigationEnd, NavigationStart, Router } from '@angular/router';
import { redirected } from '../core/api.service';
import { ConfigService } from '../core/config.service';
import { takeStartConfig } from '../dashboard/start-page';
import { baseName, parentPath } from '../core/paths';
import { ThemeService } from '../core/theme.service';
import { ItemMenu } from '../files/item-menu';
import { usePageMenu } from '../menus/context-menu';
import { FolderMenu } from './folder-menu';
import { FileActions } from '../files/file-actions';
import { FileTransfers } from '../files/file-transfers';
import { OperationsPanelComponent } from '../files/operations-panel.component';
import { ChangeFeed } from './change-feed.service';
import { LibraryItem } from '../core/models';
import { Rights } from '../core/rights';
import { EmptyStateComponent } from '../shared/empty-state.component';
import { ListingComponent } from './items/listing.component';
import { currentPosition } from './items/listing-position';
import { focusedListItem, focusItem, listedItems, MOVE_KEYS, neighbour } from './items/listing-keys';
import { initialHistoryState, readRestoreState, readRoute, RestoreState } from './library-route';
import { ListingStore } from './listing.store';
import { enterPlace } from './connection-pages';
import { LocationComponent } from './location/location.component';
import { LocationStripComponent } from './location/location-strip.component';
import { ScanPanelComponent } from './scan/scan-panel.component';
import { SelectionBarComponent } from './selection-bar.component';
import { SidebarComponent } from './sidebar/sidebar.component';
import { SidebarService } from './sidebar/sidebar.service';
import { Popovers } from './topbar/popovers.service';
import { Dialogs } from './dialogs.service';
import { ListingDialogsComponent } from './listing-dialogs.component';
import { TopbarComponent } from './topbar/topbar.component';
import { ViewerComponent } from './viewer/viewer.component';

/** Scrolling stopped this long (ms), the position is written into the history entry. */
const REMEMBER_DELAY = 250;

/** Whether the page was shown before (see ngOnInit). */
let created = false;

/**
 * The listing page: a folder of the library or a search (`?path=&q=&sort=&desc=1`), with the tag sidebar, the
 * viewer and the dialogs. Loads the configuration first; a navigation loads the listing of its route.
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
        SelectionBarComponent,
        EmptyStateComponent,
        ViewerComponent,
        ListingDialogsComponent,
        OperationsPanelComponent,
    ],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: {
        '[class.searching]': 'store.searching()',
        '[class.selecting]': 'store.selection().size > 0',
        '[class.sidebar-collapsed]': '!sidebar.open()',
        '(document:keydown)': 'onKeydown($event)',
    },
    template: `
        @if (unreachable(); as error) {
            <sfe-empty-state icon="close" heading="The server is not reachable" [text]="error" />
        } @else if (ready()) {
            <header sfeTopbar></header>
            <sfe-scan-panel />
            <div class="layout">
                <sfe-sidebar />
                <main class="page">
                    <sfe-location-strip />
                    <section sfeLocation></section>
                    <sfe-listing />
                    <sfe-selection-bar />
                    <sfe-operations-panel />
                </main>
            </div>
            <sfe-viewer />
            <!-- A chunk of their own, loaded right after the page is shown: the app's first download is smaller. -->
            @defer (on immediate) {
                <sfe-listing-dialogs />
            }
        }
    `,
})
export class LibraryPageComponent implements OnInit {
    protected readonly store = inject(ListingStore);
    protected readonly sidebar = inject(SidebarService);
    private readonly config = inject(ConfigService);
    private readonly theme = inject(ThemeService);
    private readonly popovers = inject(Popovers);
    private readonly dialogs = inject(Dialogs);
    private readonly menu = inject(ItemMenu);
    private readonly fileActions = inject(FileActions);
    private readonly transfers = inject(FileTransfers);
    private readonly changes = inject(ChangeFeed);
    private readonly router = inject(Router);
    private readonly route = inject(ActivatedRoute);
    private readonly destroyRef = inject(DestroyRef);
    private readonly topbar = viewChild(TopbarComponent);

    protected readonly ready = signal(false);
    protected readonly unreachable = signal<string | null>(null);

    constructor() {
        const title = inject(Title);
        // A right click on the background, or on what has no menu of its own: the folder listed, or the search.
        usePageMenu(inject(FolderMenu).target());
        effect(() => {
            const { path, q } = this.store.route();
            const config = this.config.config();
            if (config) title.setTitle(q ? `“${q}” – SFE` : `${baseName(path) || config.rootName} – SFE`);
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
        this.watchNavigation();
        this.store.route.set(readRoute(this.route.snapshot.queryParamMap));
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

    /**
     * The history entry of a listing remembers its scroll position and the amount of items loaded, written when
     * leaving it and when the scrolling stops, so that "back", "forward" and a reload restore them.
     */
    private watchNavigation(): void {
        let restore: RestoreState = {};
        let timer = 0;
        const subscription = this.router.events.subscribe((event) => {
            if (event instanceof NavigationStart) {
                clearTimeout(timer);
                if (event.navigationTrigger === 'popstate') {
                    restore = readRestoreState(event.restoredState);
                } else {
                    restore = {};
                    this.rememberPosition();
                }
            } else if (event instanceof NavigationEnd) {
                this.store.route.set(readRoute(this.router.routerState.snapshot.root.queryParamMap));
                void this.store.load(restore);
            }
        });
        // A reload (or a tab the browser closes and opens again) keeps the history entry: the position comes back
        // with `initialHistoryState`. It is written once the scrolling stops: Chrome ignores a `replaceState` made
        // while the page unloads for a reload.
        const scrolled = () => {
            clearTimeout(timer);
            timer = setTimeout(() => this.rememberPosition(), REMEMBER_DELAY);
        };
        const hidden = () => {
            if (document.visibilityState === 'hidden') this.rememberPosition();
        };
        window.addEventListener('scroll', scrolled, { passive: true });
        document.addEventListener('visibilitychange', hidden);
        this.destroyRef.onDestroy(() => {
            subscription.unsubscribe();
            clearTimeout(timer);
            window.removeEventListener('scroll', scrolled);
            document.removeEventListener('visibilitychange', hidden);
        });
    }

    private rememberPosition(): void {
        if (this.store.status() === 'ready')
            history.replaceState({ ...history.state, ...currentPosition(), loaded: this.store.items().length }, '');
    }

    /** New folders can be made in the folder listed. */
    private canCreateFolder(): boolean {
        return (
            !this.store.route().q &&
            this.store.status() === 'ready' &&
            !this.store.folderAccess()?.pathOnly &&
            this.store.can(Rights.createFolders)
        );
    }

    /** The item that has the keyboard focus, else the only item selected. */
    private focusedItem(): LibraryItem | null {
        const path = (document.activeElement as Element | null)
            ?.closest?.('sfe-listing [data-path]')
            ?.getAttribute('data-path');
        const focused =
            path !== null && path !== undefined ? this.store.items().find((item) => item.path === path) : undefined;
        if (focused) return focused;
        const selected = this.store.selectedItems();
        return selected.length === 1 ? selected[0] : null;
    }

    /**
     * Keys moving through the listed items once one has the focus (Tab, or a click, puts it there; until then the
     * arrows scroll the page as usual): arrows, Home, End; with Shift the items passed are selected; Space (or
     * Ctrl+Space) selects or deselects the item. Enter opens it (the link's own behaviour). True when handled.
     */
    private onListingKey(event: KeyboardEvent): boolean {
        const current = focusedListItem();
        if (!current || event.altKey || (event.target as Element).matches?.('input')) return false;
        const item = this.itemAt(current);
        if (event.key === ' ' && !event.metaKey && item) {
            event.preventDefault();
            this.store.select(item, !this.store.isSelected(item.path));
            return true;
        }
        if (!MOVE_KEYS.has(event.key) || event.ctrlKey || event.metaKey) return false;
        event.preventDefault();
        const next = neighbour(listedItems(), current, event.key);
        if (!next) return true;
        focusItem(next);
        const target = this.itemAt(next);
        if (event.shiftKey && item && target) {
            if (!this.store.isSelected(item.path)) this.store.select(item, true);
            this.store.select(target, true, true);
        }
        return true;
    }

    /**
     * Ctrl+X and Ctrl+C keep the selection (else the item with the focus) to move or copy, Ctrl+V puts it into the
     * folder listed; the browser's own copy goes on while text is selected. True when handled.
     */
    private onClipboardKey(key: string): boolean {
        const clipboard = this.transfers.clipboard();
        if (key === 'v')
            return (
                clipboard !== null &&
                this.transfers.canInto(clipboard.kind) &&
                this.transfers.paste(this.store.route().path)
            );
        if ((key !== 'x' && key !== 'c') || String(window.getSelection() ?? '')) return false;
        const items = this.store.selection().size
            ? this.store.selectedItems()
            : [this.focusedItem()].filter((item): item is LibraryItem => item !== null);
        return items.length > 0 && this.transfers.keep(key === 'x' ? 'move' : 'copy', items);
    }

    private itemAt(element: HTMLElement): LibraryItem | undefined {
        const path = element.getAttribute('data-path');
        return this.store.items().find((item) => item.path === path);
    }

    protected onKeydown(event: KeyboardEvent): void {
        // A selection checkbox is an input, but not one being typed in.
        if ((event.target as Element).closest?.('input:not([type="checkbox"]), select, textarea, dialog')) return;
        if (this.selectAllByKey(event) || this.onListingKey(event) || this.clipboardByKey(event)) return;
        if (this.newFolderByKey(event) || event.ctrlKey || event.metaKey) return;
        if (event.key === 'Delete' && !event.altKey) this.deleteByKey(event);
        // Properties: Alt+Enter as in Explorer.
        else if (event.key === 'Enter' && event.altKey && !event.shiftKey) this.propertiesByKey(event);
        else if (event.key === 'F2') this.renameByKey(event);
        else this.onPlaceKey(event);
    }

    /** Ctrl+A selects every item listed; true when done. */
    private selectAllByKey(event: KeyboardEvent): boolean {
        const ctrl = event.ctrlKey || event.metaKey;
        if (!ctrl || event.key.toLowerCase() !== 'a' || !this.store.items().length) return false;
        event.preventDefault();
        this.store.selectAll();
        return true;
    }

    /** Ctrl+C, Ctrl+X, Ctrl+V (without Alt or Shift): the clipboard of items; true when done. */
    private clipboardByKey(event: KeyboardEvent): boolean {
        const ctrl = event.ctrlKey || event.metaKey;
        if (!ctrl || event.altKey || event.shiftKey || !this.onClipboardKey(event.key.toLowerCase())) return false;
        event.preventDefault();
        return true;
    }

    /** New folder: Ctrl+Shift+N as in Explorer where the browser leaves it to the page (Chrome keeps it), Shift+N. */
    private newFolderByKey(event: KeyboardEvent): boolean {
        if (!event.shiftKey || event.altKey || event.key.toLowerCase() !== 'n' || !this.canCreateFolder()) return false;
        event.preventDefault();
        this.dialogs.name()?.newFolder();
        return true;
    }

    /** Delete: the selection, else the item with the focus; Shift: for good. */
    private deleteByKey(event: KeyboardEvent): void {
        const items = this.store.selection().size
            ? this.store.selectedItems()
            : [this.focusedItem()].filter((item): item is LibraryItem => item !== null);
        if (items.length && this.fileActions.delete(items, event.shiftKey)) event.preventDefault();
    }

    /** The properties of the item with the focus, else of the only one selected. */
    private propertiesByKey(event: KeyboardEvent): void {
        const selected = this.store.selectedItems();
        const item = this.focusedItem() ?? (selected.length === 1 ? selected[0] : null);
        if (!item || !this.menu.canSeeProperties()) return;
        event.preventDefault();
        void this.dialogs.properties()?.open(item);
    }

    /** F2 renames the item with the focus; several selected are renamed together. */
    private renameByKey(event: KeyboardEvent): void {
        if (this.menu.renameSelection()) {
            event.preventDefault();
            return;
        }
        const item = this.focusedItem();
        if (!item || !this.menu.canRename(item)) return;
        event.preventDefault();
        this.dialogs.name()?.rename(item);
    }

    /** The keys of the page: search (/), its help (?), the parent and sibling folders, Escape. */
    private onPlaceKey(event: KeyboardEvent): void {
        const { path, q } = this.store.route();
        if (event.key === '/') {
            event.preventDefault();
            this.topbar()?.searchBox().focus();
        } else if (event.key === '?') {
            event.preventDefault();
            this.dialogs.searchHelp()?.open();
        } else if ((event.key === 'Backspace' || (event.altKey && event.key === 'ArrowUp')) && !q && path) {
            event.preventDefault();
            if (!this.store.passesThrough(parentPath(path))) this.store.navigate({ path: parentPath(path) });
        } else if ((event.key === '[' || event.key === ']') && !q && this.store.siblings()) {
            const sibling = event.key === '[' ? this.store.siblings()!.previous : this.store.siblings()!.next;
            if (sibling) this.store.navigate({ path: sibling.path });
        } else if (event.key === 'Escape') {
            if (this.popovers.open()) this.popovers.close();
            else this.store.clearSelection();
        }
    }
}

import { computed, inject, Injectable } from '@angular/core';
import { ConfigService } from '../core/config.service';
import { copyText } from '../core/copy-path.service';
import { Rights } from '../core/rights';
import { ToastService } from '../core/feedback/toast.service';
import { FileTransfers, pasteTitle } from '../files/transfers/file-transfers';
import { pickedFiles } from '../files/uploads/picked-files';
import { UploadQueue } from '../files/uploads/uploads';
import { uploadConnection } from '../files/uploads/upload-places';
import { MenuEntry, MenuTarget } from '../menus/context-menu';
import { Dialogs } from './dialogs.service';
import { FolderLinkMenu } from './folder-link-menu';
import { routeParams } from './library-route';
import { ListingStore } from './listing.store';
import { FolderOrderService } from './folder-order/folder-order.service';
import { placeRefusal, readOnlyText } from './read-only';
import { saveSearchEntry } from './quick-links/save-search';
import { SearchScopeMenu } from './topbar/search-scope-menu';
import { slideshowAccepts } from './viewer/slideshow/slideshow-items';
import { ShareCommands } from '../sharing/share-commands';

/**
 * What can be done to the folder listed, or the search: the buttons of the location header and the menu of the
 * listing's background (a right click on nothing that has a menu of its own: the page's menu).
 */
@Injectable({ providedIn: 'root' })
export class FolderMenu {
    private readonly store = inject(ListingStore);
    private readonly dialogs = inject(Dialogs);
    private readonly config = inject(ConfigService);
    private readonly uploads = inject(UploadQueue);
    private readonly transfers = inject(FileTransfers);
    private readonly toasts = inject(ToastService);
    private readonly scopeMenu = inject(SearchScopeMenu);
    private readonly links = inject(FolderLinkMenu);
    private readonly order = inject(FolderOrderService);
    private readonly sharing = inject(ShareCommands);

    /**
     * Folders and files are made in the folder browsed (not in a search, nor in a folder shown only on the way to
     * another).
     */
    readonly canCreateFolder = computed(
        () => !this.store.searching() && !this.store.folderAccess()?.pathOnly && this.store.can(Rights.createFolders),
    );
    readonly canCreateFile = computed(
        () => !this.store.searching() && !this.store.folderAccess()?.pathOnly && this.store.can(Rights.createFiles),
    );
    /**
     * Tagging the files, or (browsing) setting the folder's default tags: both in the same dialog (here, with folder
     * rules).
     */
    readonly canTag = computed(
        () =>
            this.store.can(Rights.assignTags) || (!this.store.searching() && this.store.can(Rights.folderDefaultTags)),
    );
    readonly canExclude = computed(
        () => this.store.can(Rights.excludeFolders) && Boolean(this.dialogs.folderExclusions()),
    );

    newFolder(): void {
        this.dialogs.name()?.newFolder(this.store.route().path);
    }

    newFile(): void {
        this.dialogs.name()?.newFile(this.store.route().path);
    }

    /** The tags of every file of the folder browsed, or of every match of the search. */
    openScopeTags(): void {
        const { path, q } = this.store.route();
        this.dialogs.scopeTags()?.open({ path, recursive: false, query: q || null });
    }

    /** What the folder browsed is kept out of (scans, trickplay, thumbnails); null when nothing (or searching). */
    exclusions() {
        const page = this.store.listing();
        return page && !this.store.searching() && 'exclusions' in page ? (page.exclusions ?? null) : null;
    }

    openExclusions(): void {
        const page = this.store.listing();
        if (page) this.dialogs.folderExclusions()?.open(page.path, this.exclusions());
    }

    /** The menu of the listing's background: the folder listed, or the search. */
    target(): MenuTarget {
        const menu = this;
        return {
            kind: 'background',
            key: 'background',
            get name() {
                return menu.name();
            },
            entries: () => this.entries(),
        };
    }

    /** The folder header's "+ New" menu: what the folder menu offers to make or upload here. */
    newTarget(): MenuTarget {
        return {
            kind: 'background',
            key: 'newInFolder',
            name: $localize`New`,
            entries: () => this.onDisk(this.newEntries()),
        };
    }

    /** See FolderLinkMenu.linkTarget. */
    linkTarget(path: string): MenuTarget {
        return this.links.linkTarget(path);
    }

    /** See FolderLinkMenu.targetEntries. */
    targetEntries(path: string): MenuEntry[] {
        return this.links.targetEntries(path);
    }

    /** See FolderLinkMenu.linkEntries. */
    linkEntries(path: string): MenuEntry[] {
        return this.links.linkEntries(path);
    }

    entries(): MenuEntry[] {
        if (this.store.status() !== 'ready') return [];
        if (this.store.route().col) return []; // A collection has its own actions, in its heading.
        return this.store.route().q ? this.searchEntries() : this.folderEntries();
    }

    /** Uploads files picked, or a folder (`folder`), into the folder listed. */
    private pickUploads(folder: boolean): void {
        const input = document.createElement('input');
        input.type = 'file';
        input.multiple = true;
        input.webkitdirectory = folder;
        const [target, connection] = [this.store.route().path, uploadConnection(this.config)];
        input.addEventListener('change', () => void this.uploads.add(pickedFiles(input), target, connection), {
            once: true,
        });
        input.click();
    }

    /** The menu's title (phones): the folder, or the search. */
    private name(): string {
        const { path, q } = this.store.route();
        return q ? $localize`Search “${q}:query:”` : this.links.folderItem(this.store.route().path).name;
    }

    /** Seeing it again, elsewhere: Refresh (or Search again), Open in new tab. */
    private viewEntries(): MenuEntry[] {
        const searching = Boolean(this.store.route().q);
        return [
            {
                id: 'refresh',
                label: searching ? $localize`Search again` : $localize`Refresh`,
                icon: 'refresh',
                title: searching ? $localize`Run this search again.` : $localize`List this folder again, as it is now.`,
                run: () => void (searching ? this.store.load() : this.store.refresh()),
                group: 'view',
            },
            {
                id: 'newTab',
                label: $localize`Open in new tab`,
                icon: 'external',
                title: searching
                    ? $localize`Open this search in a tab of its own.`
                    : $localize`Open this folder in a tab of its own.`,
                href: this.store.pageUrl(routeParams(this.store.route())),
                newTab: true,
                group: 'view',
            },
            ...this.keepOrderEntry(),
            ...this.stacksEntry(),
            ...this.slideshowEntry(),
        ];
    }

    /** Pairs and stacks as one tile, or every file apart (picture-stacks.md); offered when some are loaded. */
    private stacksEntry(): MenuEntry[] {
        const stacks = this.store.stacks;
        if (!stacks.found().size) return [];
        const on = stacks.on();
        return [
            {
                id: 'stacks',
                label: $localize`Group pairs and bursts`,
                icon: 'stack',
                title: on
                    ? $localize`A RAW file and its JPEG, a Live Photo and a burst each show as one tile. Choose this \
again to show every file on its own in this browser.`
                    : $localize`Show a RAW file and its JPEG, a Live Photo and a burst each as one tile \
in this browser.`,
                checked: on,
                run: () => stacks.turn(!on),
                group: 'view',
            },
        ];
    }

    /** Plays the pictures listed as a slideshow, from the first one (slideshow.md); offered when one is loaded. */
    private slideshowEntry(): MenuEntry[] {
        const viewer = this.dialogs.viewer();
        if (!viewer || !this.store.items().some(slideshowAccepts(false))) return [];
        return [
            {
                id: 'slideshow',
                label: $localize`Slideshow`,
                icon: 'slideshow',
                title: this.store.route().q
                    ? $localize`Show the pictures that this search found, one after another.`
                    : $localize`Show the pictures of this folder, one after another.`,
                run: () => void viewer.slideshow.start(),
                group: 'view',
            },
        ];
    }

    /** Keep the order shown for this folder, or forget it (folder-order.md); library folders, with the right. */
    private keepOrderEntry(): MenuEntry[] {
        if (!this.order.available()) return [];
        const kept = Boolean(this.order.kept());
        return [
            {
                id: 'keepOrder',
                label: $localize`Keep this order for this folder`,
                icon: 'bookmark',
                title: kept
                    ? $localize`This folder keeps its own order. Choose it again to list the folder in the order of \
the other folders.`
                    : $localize`Keep this order for this folder only. It stays when you list the other folders in \
another order.`,
                checked: kept,
                run: () => void (kept ? this.order.forget() : this.order.keep()),
                group: 'view',
            },
        ];
    }

    private selectAllEntry(): MenuEntry[] {
        if (!this.store.items().length) return [];
        return [
            {
                id: 'selectAll',
                label: $localize`Select all`,
                icon: 'check',
                shortcut: 'Ctrl+A',
                title: this.store.route().q
                    ? $localize`Select every result loaded so far (Ctrl+A).`
                    : $localize`Select every item loaded so far (Ctrl+A).`,
                run: () => this.store.selectAll(),
                group: 'clipboard',
            },
        ];
    }

    private searchEntries(): MenuEntry[] {
        const entries = [...this.viewEntries(), ...this.selectAllEntry()];
        if (this.canTag())
            entries.push({
                id: 'tags',
                label: $localize`Tag the results…`,
                icon: 'tag',
                title: $localize`Add or remove tags on all the results of this search (asks first).`,
                run: () => this.openScopeTags(),
                group: 'organise',
            });
        const searchIn = this.scopeMenu.entry();
        if (searchIn) entries.push({ ...searchIn, group: 'organise' });
        // The filter panel's own button gives way to others on narrow phones.
        if (this.dialogs.searchFilters())
            entries.push({
                id: 'filters',
                label: $localize`Filters…`,
                icon: 'filter',
                title: $localize`Filter this search by type, date, size, tags and more, and count what it finds.`,
                run: () => this.dialogs.searchFilters()?.open(),
                group: 'organise',
            });
        const href = this.store.pageUrl(routeParams(this.store.route()));
        entries.push(...saveSearchEntry(this.store.route(), this.config, this.dialogs));
        entries.push(...this.sharing.searchEntry(this.store.route().q, this.store.route().path));
        entries.push({
            id: 'copyLink',
            label: $localize`Copy link`,
            icon: 'copy',
            title: $localize`Copy the address of this search.`,
            run: () => void this.copyLink(href),
            group: 'save',
        });
        return entries;
    }

    private folderEntries(): MenuEntry[] {
        const path = this.store.route().path;
        const entries = [...this.viewEntries(), ...this.newEntries()];
        const clipboard = this.transfers.clipboard();
        if (clipboard && this.transfers.canInto(clipboard.kind))
            entries.push({
                id: 'paste',
                label: $localize`Paste`,
                icon: 'paste',
                shortcut: 'Ctrl+V',
                title: pasteTitle(clipboard),
                run: () => this.transfers.paste(path),
                group: 'clipboard',
            });
        entries.push(...this.selectAllEntry());
        if (this.canTag())
            entries.push({
                id: 'tags',
                label: $localize`Tags of this folder…`,
                icon: 'tag',
                title: $localize`Add or remove tags on all the files of this folder, or set the tags new files get \
(asks first).`,
                run: () => this.openScopeTags(),
                group: 'organise',
            });
        if (this.canExclude())
            entries.push({
                id: 'exclusions',
                label: $localize`Scans and previews…`,
                icon: 'scan',
                title: $localize`Keep this folder out of scans, trickplay or thumbnails, \
for everyone using this space.`,
                run: () => this.openExclusions(),
                group: 'organise',
            });
        entries.push(...this.links.shared(path), ...this.sharing.folderEntry(path), ...this.links.properties(path));
        return this.onDisk(entries);
    }

    /** What makes something in the folder greyed out when the disk takes no change there (item-access.md). */
    private onDisk(entries: MenuEntry[]): MenuEntry[] {
        const reason = placeRefusal(this.store.listing());
        if (!reason) return entries;
        const title = readOnlyText(reason);
        return entries.map((entry) =>
            entry.group === 'new' || entry.id === 'paste' ? { ...entry, disabled: true, title } : entry,
        );
    }

    /** Making something in the folder listed: New folder…, New file…, uploads. */
    newEntries(): MenuEntry[] {
        const entries: MenuEntry[] = [];
        if (this.canCreateFolder())
            entries.push({
                id: 'newFolder',
                label: $localize`New folder…`,
                icon: 'folder-plus',
                shortcut: 'Shift+N',
                title: $localize`Make a new folder in this folder (Shift+N).`,
                run: () => this.newFolder(),
                group: 'new',
            });
        if (this.canCreateFile())
            entries.push({
                id: 'newFile',
                label: $localize`New file…`,
                icon: 'file-plus',
                title: $localize`Make a new empty file in this folder.`,
                run: () => this.newFile(),
                group: 'new',
            });
        if (this.uploads.canUploadInto())
            entries.push(
                {
                    id: 'upload',
                    label: $localize`Upload files…`,
                    icon: 'upload',
                    title: $localize`Upload files into this folder (or drop them on the page).`,
                    run: () => this.pickUploads(false),
                    group: 'new',
                },
                {
                    id: 'uploadFolder',
                    label: $localize`Upload a folder…`,
                    icon: 'folder-up',
                    title: $localize`Upload a folder and everything in it into this folder.`,
                    run: () => this.pickUploads(true),
                    group: 'new',
                },
            );
        return entries;
    }

    private async copyLink(href: string): Promise<void> {
        try {
            await copyText(new URL(href, document.baseURI).href);
            this.toasts.show($localize`Link copied.`);
        } catch {
            this.toasts.show($localize`Could not copy the link.`, { level: 'error' });
        }
    }
}

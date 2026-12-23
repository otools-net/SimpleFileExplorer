import {
    afterNextRender,
    ChangeDetectionStrategy,
    Component,
    computed,
    DestroyRef,
    ElementRef,
    inject,
    viewChild,
} from '@angular/core';
import { RouterLink } from '@angular/router';
import { joinParts } from '../../core/format';
import { icu } from '../../core/i18n/icu';
import { IconComponent } from '../../shared/icon.component';
import { DefaultTagsBadgeComponent } from '../../tags/default-tags-badge.component';
import { exclusionChip, exclusionTitle } from '../items/exclusions';
import { FolderMenu } from '../folder-menu';
import { ContextMenu, ContextMenuDirective } from '../../menus/context-menu';
import { ListingStore } from '../listing.store';
import { SearchBoxState } from '../search-explain/search-box-state';
import { SearchExplainComponent } from '../search-explain/search-explain.component';
import { FolderNavComponent } from './folder-nav.component';
import { FolderFilter } from '../folder-filter/folder-filter';
import { FolderFilterBoxComponent } from '../folder-filter/folder-filter-box.component';
import { TreeButtonComponent } from './tree-button.component';
import { LocationLinks } from './location-links.service';
import { SortMenu } from './sort-menu';
import { READ_ONLY_LABEL, readOnlyReason, readOnlyText } from '../read-only';

/**
 * Where the listing is: folder navigation, breadcrumbs, the folder's ⋯ and + New menus, the search in words, the counts
 * and the sort (one button, `SortMenu`).
 */
@Component({
    selector: 'section[sfeLocation]',
    imports: [
        IconComponent,
        RouterLink,
        ContextMenuDirective,
        SearchExplainComponent,
        FolderNavComponent,
        TreeButtonComponent,
        DefaultTagsBadgeComponent,
        FolderFilterBoxComponent,
    ],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'location' },
    templateUrl: './location.component.html',
})
export class LocationComponent {
    protected readonly store = inject(ListingStore);
    protected readonly search = inject(SearchBoxState);
    protected readonly links = inject(LocationLinks);
    protected readonly folder = inject(FolderMenu);
    protected readonly sort = inject(SortMenu);
    protected readonly filter = inject(FolderFilter);
    private readonly contextMenu = inject(ContextMenu);

    private readonly head = viewChild.required<ElementRef<HTMLElement>>('head');

    protected readonly canTag = this.folder.canTag;

    /** "+ New" shows while the folder listed takes something new (a folder, a file or an upload). */
    protected readonly canMake = computed(() => !this.store.route().q && this.folder.newEntries().length > 0);
    /** The sort button's name: the order, and whether the folder keeps it. */
    protected readonly sortLabel = computed(() => {
        const order = this.store.descending()
            ? $localize`Sorted by ${this.sort.label()}:field:, descending.`
            : $localize`Sorted by ${this.sort.label()}:field:, ascending.`;
        return this.sort.kept() ? $localize`${order}:order: This folder keeps this order.` : order;
    });
    protected readonly canExclude = this.folder.canExclude;
    protected readonly readOnlyLabel = READ_ONLY_LABEL;

    protected readonly moreTitle = computed(() =>
        this.store.route().q
            ? $localize`Actions on this search.`
            : $localize`Actions on this folder: tags, quick link, copy the path and more.`,
    );
    /** What the folder browsed is kept out of (scans, trickplay, thumbnails): a small note for everyone. */
    private readonly exclusions = computed(() => this.folder.exclusions());
    protected readonly exclusion = computed(() => exclusionChip(this.exclusions()));
    protected readonly exclusionTitle = computed(() =>
        exclusionTitle(this.exclusions(), this.store.listing()?.path ?? ''),
    );
    protected readonly exclusionEditTitle = computed(
        () => $localize`${this.exclusionTitle()}:hint: Click to change it.`,
    );
    /** The default tags of the folder browsed, its own and its parents': for everyone. */
    protected readonly defaultTags = computed(() => {
        const page = this.store.listing();
        const defaults = page && !this.store.searching() && 'defaultTags' in page ? (page.defaultTags ?? null) : null;
        return defaults && (defaults.own.length || defaults.inherited.length) ? defaults : null;
    });
    protected readonly folderLabel = computed(() =>
        this.store.route().path ? `“${this.folderName()}”` : $localize`the top of the library`,
    );
    /** Why the session can't change the folder browsed, the chip's hint; null when it can (no chip). */
    protected readonly readOnly = computed(() => {
        const reason = readOnlyReason(this.store.listing());
        return reason && this.store.status() === 'ready' ? readOnlyText(reason) : null;
    });

    protected readonly summary = computed(() => {
        const page = this.store.listing();
        if (!page || this.store.status() !== 'ready') return '';
        if (this.store.route().q) {
            const total = this.store.total();
            const count = total?.count ?? this.store.items().length;
            const more = total ? total.capped : this.store.hasMore();
            return count ? searchSummary(count, more, page.path) : '';
        }
        return 'directoryCount' in page
            ? joinParts([
                  page.directoryCount
                      ? icu($localize`{count, plural, one {# folder} other {# folders}}`, {
                            count: page.directoryCount,
                        })
                      : null,
                  page.fileCount
                      ? icu($localize`{count, plural, one {# file} other {# files}}`, { count: page.fileCount })
                      : null,
              ])
            : '';
    });

    /** The folder browsed, named as its breadcrumb (the library's name for the root). */
    protected readonly folderName = computed(() => this.links.crumbs().at(-1)?.name ?? '');

    protected readonly scopeTagsTitle = computed(() =>
        this.store.searching()
            ? $localize`Add or remove tags on all the results of this search (asks first).`
            : $localize`Add or remove tags on all the files of this folder, or of its sub-folders too (asks first).`,
    );

    constructor() {
        // Tells the compact bar when the header is under the top bar (or above the screen).
        const destroyRef = inject(DestroyRef);
        afterNextRender(() => {
            const topbar = parseFloat(getComputedStyle(document.documentElement).getPropertyValue('--topbar-h')) || 60;
            const observer = new IntersectionObserver(
                ([entry]) => this.links.headHidden.set(!entry.isIntersecting && entry.boundingClientRect.top < topbar),
                { rootMargin: `-${topbar}px 0px 0px 0px` },
            );
            observer.observe(this.head().nativeElement);
            destroyRef.onDestroy(() => {
                observer.disconnect();
                this.links.headHidden.set(false);
            });
        });
    }

    /** The folder's menu (New folder, Upload…, Tags, quick link, Copy full path, Properties…), under the button. */
    protected openFolderMenu(event: MouseEvent): void {
        event.preventDefault();
        event.stopPropagation();
        this.contextMenu.toggle(this.folder.target(), event.currentTarget as HTMLElement);
    }
    /** The "+ New" menu: new folder, new file, upload files, upload a folder. */
    protected openNewMenu(button: HTMLElement): void {
        this.contextMenu.toggle(this.folder.newTarget(), button);
    }

    protected openSortMenu(button: HTMLElement): void {
        this.contextMenu.toggle(this.sort.target(), button);
    }

    protected openExclusions(): void {
        this.folder.openExclusions();
    }

    /** The tags of every file of the folder browsed, or of every match of the search. */
    protected openScopeTags(): void {
        this.folder.openScopeTags();
    }

    /** The folder filter's button: a folder of the library or of a connection, not a search nor the timeline. */
    protected readonly canFilter = computed(() => FolderFilter.filterable(this.store.route(), this.store.timeline()));

    /** Opens the folder filter, or closes it and lists the whole folder again. */
    protected toggleFilter(): void {
        if (!this.filter.open()) {
            this.filter.show(this.store.route(), this.store.total()?.count ?? null);
            return;
        }
        const filtered = this.filter.applied() !== '';
        this.filter.close();
        if (filtered) void this.store.load();
    }
}

/** "12 results in Photos", "500+ results": the count of a search's results, and where it looks when not everywhere. */
function searchSummary(count: number, more: boolean, path: string): string {
    if (path)
        return more
            ? icu($localize`{count, plural, one {#+ result in {path}} other {#+ results in {path}}}`, { count, path })
            : icu($localize`{count, plural, one {# result in {path}} other {# results in {path}}}`, { count, path });
    return more
        ? icu($localize`{count, plural, one {#+ result} other {#+ results}}`, { count })
        : icu($localize`{count, plural, one {# result} other {# results}}`, { count });
}

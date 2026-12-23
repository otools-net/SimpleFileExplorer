import { ChangeDetectionStrategy, Component, computed, inject, OnInit, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ConfigService } from '../../core/config.service';
import { kindIcon } from '../../core/format';
import { QuickLink } from '../library.models';
import { ContextMenuDirective, MenuTarget } from '../../menus/context-menu';
import { ToastService } from '../../core/feedback/toast.service';
import { IconComponent } from '../../shared/icon.component';
import { ListingStore } from '../listing.store';
import { SidebarService } from '../sidebar/sidebar.service';
import { isSearchLink, linkKey, QuickLinksService } from './quick-links.service';
import { searchLinkHint, searchLinkParams } from './search-links';
import { QuickLinkMenu, removeTitle } from './quick-link-menu';
import { QuickLinkDrops } from './quick-link-drops';

/**
 * The sidebar's quick links: folders open their listing, files open in their folder (media in the viewer). Folders
 * and files dragged from the page are added where they are dropped, links are dragged to reorder them; on phones
 * (no drag and drop) the Edit button shows buttons moving and removing them.
 */
@Component({
    selector: 'section[sfeQuickLinks]',
    imports: [IconComponent, RouterLink, ContextMenuDirective],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: {
        class: 'sidebar-section quick-links',
        '[attr.aria-label]': 'label',
        '[hidden]': '!links.enabled()',
        '[class.drop-ready]': 'links.dragging()',
        '[class.drop-over]': 'drops.dropIndex() !== null',
        '[class.editing]': 'editing()',
        '(dragover)': 'drops.over($event)',
        '(dragleave)': 'drops.leave($event)',
        '(drop)': 'drops.drop($event)',
        '(document:dragstart)': 'drops.pageStart($event)',
        '(document:dragend)': 'drops.end()',
        '(document:drop)': 'drops.end()',
    },
    templateUrl: './quick-links.component.html',
})
export class QuickLinksComponent implements OnInit {
    protected readonly links = inject(QuickLinksService);
    protected readonly store = inject(ListingStore);
    protected readonly config = inject(ConfigService);
    private readonly sidebar = inject(SidebarService);
    private readonly toasts = inject(ToastService);
    private readonly menu = inject(QuickLinkMenu);

    protected readonly editing = signal(false);
    protected readonly drops = new QuickLinkDrops(() => this.editing());
    protected readonly emptyText = $localize`No quick links yet. Drag folders and files here, or choose Add to quick \
links in their menu, to keep them at hand.`;
    protected readonly label = $localize`Quick links`;
    protected readonly doneTitle = $localize`Stop editing the quick links.`;
    protected readonly doneLabel = $localize`Done`;
    protected readonly editTitle = $localize`Edit the quick links: move and remove them.`;
    protected readonly editLabel = $localize`Edit the quick links`;
    protected readonly removeTitle = removeTitle;

    private readonly route = computed(() => this.store.route());
    protected readonly key = linkKey;
    protected readonly isSearch = isSearchLink;
    protected readonly searchParams = searchLinkParams;

    ngOnInit(): void {
        void this.links.load();
    }

    protected icon(link: QuickLink): string {
        return kindIcon[link.kind];
    }

    protected moveUpLabel(link: QuickLink): string {
        return $localize`Move ${link.name}:name: up`;
    }

    protected moveDownLabel(link: QuickLink): string {
        return $localize`Move ${link.name}:name: down`;
    }

    protected removeLabel(link: QuickLink): string {
        return $localize`Remove ${link.name}:name: from the quick links`;
    }

    protected isCurrent(link: QuickLink): boolean {
        const route = this.route();
        if (isSearchLink(link)) return !route.c && !route.all && route.q === link.query && route.path === link.path;
        return link.kind === 'directory' && !route.q && route.path === link.path;
    }

    protected hint(link: QuickLink): string {
        if (isSearchLink(link)) return searchLinkHint(link);
        const where = link.path ? `/${link.path}` : $localize`${link.name}:name: (the top of the library)`;
        return link.exists ? where : $localize`${where}:place:: not there any more (moved, renamed or deleted).`;
    }

    protected openFolder(event: MouseEvent, link: QuickLink): void {
        if (!this.plainClick(event)) return;
        if (!link.exists) {
            event.preventDefault();
            this.notFound(link);
            return;
        }
        this.sidebar.closeIfOverlay();
    }

    /** A plain click shows the file in its folder (media in the viewer); others (new tab...) follow the link. */
    protected openFile(event: MouseEvent, link: QuickLink): void {
        if (!this.plainClick(event)) return;
        event.preventDefault();
        if (!link.exists) {
            this.notFound(link);
            return;
        }
        this.sidebar.closeIfOverlay();
        this.store.reveal(link.path);
    }

    /** The menu of a quick link (QuickLinkMenu). */
    protected menuTarget(link: QuickLink, index: number): MenuTarget {
        return this.menu.target(link, index);
    }

    private plainClick(event: MouseEvent): boolean {
        return event.button === 0 && !event.ctrlKey && !event.metaKey && !event.shiftKey && !event.altKey;
    }

    /** A gone target stays listed (it may come back): the user removes it. */
    private notFound(link: QuickLink): void {
        if (isSearchLink(link)) {
            this.toasts.show(
                $localize`The folder that “${link.name}:name:” searches is not there any more. It was moved, renamed \
or deleted. Remove the search with ×.`,
            );
            return;
        }
        this.toasts.show(
            $localize`“${link.name}:name:” is not there any more: it was moved, renamed or deleted. \
Remove its link with ×.`,
        );
    }
}

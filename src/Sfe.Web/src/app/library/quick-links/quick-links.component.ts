import { ChangeDetectionStrategy, Component, computed, ElementRef, inject, OnInit, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ConfigService } from '../../core/config.service';
import { kindIcon } from '../../core/format';
import { QuickLink } from '../library.models';
import { ContextMenuDirective, MenuTarget } from '../../menus/context-menu';
import { ToastService } from '../../core/toast.service';
import { IconComponent } from '../../shared/icon.component';
import { ListingStore } from '../listing.store';
import { SidebarService } from '../sidebar/sidebar.service';
import { DRAG_ITEMS, DRAG_LINK, QuickLinksService } from './quick-links.service';
import { QuickLinkMenu, removeTitle } from './quick-link-menu';
import { dragItemsData, parseDragItems } from '../../files/drag-items';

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
        '[class.drop-over]': 'dropIndex() !== null',
        '[class.editing]': 'editing()',
        '(dragover)': 'onDragOver($event)',
        '(dragleave)': 'onDragLeave($event)',
        '(drop)': 'onDrop($event)',
        '(document:dragstart)': 'onPageDragStart($event)',
        '(document:dragend)': 'endDrag()',
        '(document:drop)': 'endDrag()',
    },
    templateUrl: './quick-links.component.html',
})
export class QuickLinksComponent implements OnInit {
    protected readonly links = inject(QuickLinksService);
    protected readonly store = inject(ListingStore);
    protected readonly config = inject(ConfigService);
    private readonly sidebar = inject(SidebarService);
    private readonly toasts = inject(ToastService);
    private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
    private readonly menu = inject(QuickLinkMenu);

    protected readonly editing = signal(false);
    /**
     * Where a drop would go: before the link at this index (the list's length: at the end); null while nothing is over
     * it.
     */
    protected readonly dropIndex = signal<number | null>(null);
    /** The link being dragged to another place. */
    protected readonly moving = signal<string | null>(null);
    protected readonly emptyText = $localize`No quick links yet. Drag folders and files here, or use their pin button, \
to keep them at hand.`;
    protected readonly label = $localize`Quick links`;
    protected readonly doneTitle = $localize`Stop editing the quick links.`;
    protected readonly doneLabel = $localize`Done`;
    protected readonly editTitle = $localize`Edit the quick links: move and remove them.`;
    protected readonly editLabel = $localize`Edit the quick links`;
    private readonly route = computed(() => this.store.route());
    protected readonly removeTitle = removeTitle;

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
        return link.kind === 'directory' && !route.q && route.path === link.path;
    }

    protected hint(link: QuickLink): string {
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

    /* ---------- Drag and drop ---------- */

    /** A drag started on the page: a folder or file (or the selection) can be dropped here. */
    protected onPageDragStart(event: DragEvent): void {
        // A finger drags nothing (a long press selects): Move to… and Copy to… do it there.
        if (
            typeof matchMedia === 'function' &&
            matchMedia('(hover: none) and (pointer: coarse)').matches &&
            !matchMedia('(any-pointer: fine)').matches
        ) {
            event.preventDefault();
            return;
        }
        if (!this.links.enabled() || !event.dataTransfer) return;
        const paths = this.links.dragPaths(event.target);
        if (!paths?.length) return;
        event.dataTransfer.setData(DRAG_ITEMS, dragItemsData(paths, this.config.place()?.id ?? null));
        // Every effect: dropping a file's link elsewhere (another tab, the desktop) keeps working, and on a folder of
        // the page it is moved or copied (OperationsPanelComponent).
        event.dataTransfer.effectAllowed = 'all';
        this.links.dragging.set(true);
    }

    protected startMove(event: DragEvent, link: QuickLink): void {
        if (this.editing() || !event.dataTransfer) return;
        event.dataTransfer.setData(DRAG_LINK, link.path);
        event.dataTransfer.effectAllowed = 'move';
        this.moving.set(link.path);
    }

    protected onDragOver(event: DragEvent): void {
        const types = event.dataTransfer?.types ?? [];
        const moving = types.includes(DRAG_LINK);
        if (!moving && (!types.includes(DRAG_ITEMS) || !this.links.addable())) return;
        event.preventDefault();
        event.dataTransfer!.dropEffect = moving ? 'move' : 'link';
        this.dropIndex.set(this.indexAt(event.clientY));
    }

    protected onDragLeave(event: DragEvent): void {
        if (!(event.relatedTarget instanceof Node) || !this.host.contains(event.relatedTarget))
            this.dropIndex.set(null);
    }

    protected onDrop(event: DragEvent): void {
        const index = this.dropIndex() ?? this.indexAt(event.clientY);
        const data = event.dataTransfer;
        this.endDrag();
        if (!data) return;
        const moved = data.getData(DRAG_LINK);
        const items = data.getData(DRAG_ITEMS);
        if (!moved && !items) return;
        event.preventDefault();
        if (moved) {
            void this.links.move(moved, index);
            return;
        }
        // Links are the library's: items of a connection (dragged from another tab) are not added.
        const dragged = parseDragItems(items);
        if (dragged.connection === null && dragged.paths.length) void this.links.add(dragged.paths, index);
    }

    protected endDrag(): void {
        this.links.dragging.set(false);
        this.moving.set(null);
        this.dropIndex.set(null);
    }

    /** The link a drop at `y` goes before: the first whose middle is below it (the list's length after the last). */
    private indexAt(y: number): number {
        const items = [...this.host.querySelectorAll<HTMLElement>('li.quick-link')];
        const index = items.findIndex((item) => {
            const box = item.getBoundingClientRect();
            return y < box.top + box.height / 2;
        });
        return index < 0 ? items.length : index;
    }

    private plainClick(event: MouseEvent): boolean {
        return event.button === 0 && !event.ctrlKey && !event.metaKey && !event.shiftKey && !event.altKey;
    }

    /** A gone target stays listed (it may come back): the user removes it. */
    private notFound(link: QuickLink): void {
        this.toasts.show(
            $localize`“${link.name}:name:” is not there any more: it was moved, renamed or deleted. \
Remove its link with ×.`,
        );
    }
}

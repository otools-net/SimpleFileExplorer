import { ElementRef, inject, signal } from '@angular/core';
import { ConfigService } from '../../core/config.service';
import { QuickLink } from '../library.models';
import { DRAG_ITEMS, DRAG_LINK, linkKey, QuickLinksService } from './quick-links.service';
import { dragItemsData, parseDragItems } from '../../files/commands/drag-items';

/**
 * Drag and drop of the quick links: folders and files dragged from the page are added where they are dropped, links
 * are dragged to reorder them. Made in the injection context of the list (QuickLinksComponent), whose element takes
 * the drops; `editing` tells when the links are being edited (they are not dragged then).
 */
export class QuickLinkDrops {
    private readonly links = inject(QuickLinksService);
    private readonly config = inject(ConfigService);
    private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;

    /**
     * Where a drop would go: before the link at this index (the list's length: at the end); null while nothing is over
     * it.
     */
    readonly dropIndex = signal<number | null>(null);
    /** The link being dragged to another place (its `linkKey`). */
    readonly moving = signal<string | null>(null);

    constructor(private readonly editing: () => boolean) {}

    /** A drag started on the page: a folder or file (or the selection) can be dropped here. */
    pageStart(event: DragEvent): void {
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

    /** A link dragged to another place in the list. */
    startMove(event: DragEvent, link: QuickLink): void {
        if (this.editing() || !event.dataTransfer) return;
        event.dataTransfer.setData(DRAG_LINK, linkKey(link));
        event.dataTransfer.effectAllowed = 'move';
        this.moving.set(linkKey(link));
    }

    /** Takes a link moved, or items of the page while links can be added, and shows where they would go. */
    over(event: DragEvent): void {
        const transfer = event.dataTransfer;
        const types = transfer?.types ?? [];
        const moving = types.includes(DRAG_LINK);
        if (!transfer || (!moving && (!types.includes(DRAG_ITEMS) || !this.links.addable()))) return;
        event.preventDefault();
        transfer.dropEffect = moving ? 'move' : 'link';
        this.dropIndex.set(this.indexAt(event.clientY));
    }

    /** The pointer left the list (not for one of its children). */
    leave(event: DragEvent): void {
        if (!(event.relatedTarget instanceof Node) || !this.host.contains(event.relatedTarget))
            this.dropIndex.set(null);
    }

    /** Moves the link dropped, or adds the library's items dropped, where the drop is. */
    drop(event: DragEvent): void {
        const index = this.dropIndex() ?? this.indexAt(event.clientY);
        const data = event.dataTransfer;
        this.end();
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

    /** The drag is over, here or anywhere on the page. */
    end(): void {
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
}

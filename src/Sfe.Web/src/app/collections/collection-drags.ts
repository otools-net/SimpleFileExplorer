import { inject } from '@angular/core';
import { parseDragItems } from '../files/commands/drag-items';
import { DRAG_ITEMS } from '../library/quick-links/quick-links.service';
import { CollectionState } from './collection-state';

/** The files of the listing a drag can drop on: one goes before the file it is dropped on. */
const FILE_TARGET = 'sfe-listing [data-path]';

/**
 * Drags that reorder the account's own collection listed (collections.md): listed files dropped on another file go
 * before it, the one under the pointer marked meanwhile. The drag itself starts as any drag of listed items
 * (`ItemDrops.start` sets the paths); drops on folders and from the computer are `ItemDrops`' own. Made in the
 * injection context of the collection's heading.
 */
export class CollectionDrags {
    private readonly state = inject(CollectionState);
    private lit: HTMLElement | null = null;

    over(event: DragEvent): void {
        const target = this.target(event);
        this.highlight(target);
        if (!target || !event.dataTransfer) return;
        event.preventDefault();
        event.dataTransfer.dropEffect = 'move';
    }

    leave(event: DragEvent): void {
        if (this.lit && !(event.relatedTarget instanceof Node && this.lit.contains(event.relatedTarget)))
            this.highlight(null);
    }

    drop(event: DragEvent): void {
        const target = this.target(event);
        const data = event.dataTransfer?.getData(DRAG_ITEMS);
        this.end();
        const before = target?.getAttribute('data-path');
        if (!before || !data) return;
        const paths = parseDragItems(data).paths.filter((path) => path !== before);
        if (!paths.length) return;
        event.preventDefault();
        void this.state.editor()?.move({ paths, before });
    }

    end(): void {
        this.highlight(null);
    }

    /** The listed file under the pointer, while listed items of the account's own collection are dragged. */
    private target(event: DragEvent): HTMLElement | null {
        if (!this.state.editable() || !event.dataTransfer?.types.includes(DRAG_ITEMS)) return null;
        return event.target instanceof Element ? event.target.closest<HTMLElement>(FILE_TARGET) : null;
    }

    private highlight(target: HTMLElement | null): void {
        if (this.lit === target) return;
        this.lit?.classList.remove('collection-drop-before');
        target?.classList.add('collection-drop-before');
        this.lit = target;
    }
}

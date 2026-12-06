import { inject } from '@angular/core';
import { LibraryItem } from '../../core/models/models';
import { ConfigService } from '../../core/config.service';
import { Rights } from '../../core/rights';
import { ListingStore } from '../../library/listing.store';
import { DRAG_ITEMS } from '../../library/quick-links/quick-links.service';
import { FileTransfers } from '../transfers/file-transfers';
import { droppedFiles } from '../uploads/picked-files';
import { UploadQueue } from '../uploads/uploads';
import { uploadConnection } from '../uploads/upload-places';
import { dragItemsData, parseDragItems } from './drag-items';
import { PlaceTransfers } from '../transfers/place-transfers';

/**
 * Drop targets: listed folders, the folders of the location bar and of the folder tree (`data-drop` holding their
 * path). The tree's are the library's whatever is listed (`data-drop-library`).
 */
const DROP_TARGET = '[data-drop]';

/**
 * The drops of the page: listed items onto folders, a move or a copy with Ctrl (a drag starting in the quick links
 * sets its own data, see QuickLinksComponent); files and folders from the computer, uploaded into the folder dropped
 * on, else the folder listed. The folder under the pointer is lit while it would take the drop. Made in the injection
 * context of the component listening to the document's drag events (OperationsPanelComponent).
 */
export class ItemDrops {
    private readonly transfers = inject(FileTransfers);
    private readonly uploads = inject(UploadQueue);
    private readonly store = inject(ListingStore);
    private readonly config = inject(ConfigService);
    private readonly places = inject(PlaceTransfers);
    /** The folder under the pointer during a drag. */
    private lit: HTMLElement | null = null;

    /** Dragged items may be moved as well as copied (the quick links set the data). */
    start(event: DragEvent): void {
        const element =
            event.target instanceof Element ? event.target.closest<HTMLElement>('sfe-listing [data-path]') : null;
        const path = element?.getAttribute('data-path');
        if (path == null || !event.dataTransfer) return;
        const paths = this.store.isSelected(path)
            ? this.store.selectedItems().map((item) => item.path)
            : this.store.stacks.pathsOf(path);
        if (!event.dataTransfer.getData(DRAG_ITEMS))
            event.dataTransfer.setData(DRAG_ITEMS, dragItemsData(paths, this.places.here()));
        event.dataTransfer.effectAllowed = 'all';
    }

    /** Lights the folder under the pointer, and takes the drop where it is allowed. */
    over(event: DragEvent): void {
        if (this.isUpload(event)) {
            const place = this.uploadPlace(event);
            this.highlight(place?.element ?? null);
            if (place) {
                event.preventDefault();
                if (event.dataTransfer) event.dataTransfer.dropEffect = 'copy';
            }
            return;
        }
        const target = this.dropTarget(event);
        this.highlight(target);
        if (!target || !event.dataTransfer?.types.includes(DRAG_ITEMS)) return;
        const copy = event.ctrlKey || event.metaKey;
        if (!this.allowed(target, copy ? 'copy' : 'move')) return;
        event.preventDefault();
        event.dataTransfer.dropEffect = copy ? 'copy' : 'move';
    }

    /** The pointer left the folder lit (not for one of its children). */
    leave(event: DragEvent): void {
        if (this.lit && !(event.relatedTarget instanceof Node && this.lit.contains(event.relatedTarget)))
            this.highlight(null);
    }

    /** Uploads the files dropped, or moves (copies, with Ctrl) the items dropped into the folder. */
    drop(event: DragEvent): void {
        if (this.isUpload(event)) {
            this.dropFiles(event);
            return;
        }
        const target = this.dropTarget(event);
        const data = event.dataTransfer?.getData(DRAG_ITEMS);
        this.end();
        if (!target || !data) return;
        const kind = event.ctrlKey || event.metaKey ? 'copy' : 'move';
        if (!this.allowed(target, kind)) return;
        const into = this.dropPath(target);
        const dragged = parseDragItems(data);
        const places = { from: dragged.connection, to: this.placeOf(target) };
        // Within one place, a folder can't go into itself (nor where it is).
        const paths = dragged.paths.filter(
            (path) => places.from !== places.to || (path !== into && !into.startsWith(`${path}/`)),
        );
        if (!paths.length) return;
        event.preventDefault();
        void this.transfers.transfer(kind, paths, into, places);
    }

    /** The drag is over: nothing lit. */
    end(): void {
        this.highlight(null);
    }

    private dropFiles(event: DragEvent): void {
        const place = this.uploadPlace(event);
        this.end();
        if (!place || !event.dataTransfer) return;
        const connection = place.element?.hasAttribute('data-drop-library') ? null : uploadConnection(this.config);
        event.preventDefault();
        // The items are read at once: the browser empties them once the event is over. They go to the place listed
        // now (the library's or a connection's), even if the listing changes meanwhile.
        void droppedFiles(event.dataTransfer).then((files) => this.uploads.add(files, place.path, connection));
    }

    /** Files dragged from the computer (not items of the page). */
    private isUpload(event: DragEvent): boolean {
        const types = event.dataTransfer?.types ?? [];
        return types.includes('Files') && !types.includes(DRAG_ITEMS);
    }

    /**
     * Where dropped files go: a folder of the page under the pointer, else the folder listed (anywhere on the listing).
     */
    private uploadPlace(event: DragEvent): { path: string; element: HTMLElement | null } | null {
        const target = this.dropTarget(event);
        if (target) {
            const path = this.dropPath(target);
            const folder = this.store.items().find((item) => item.path === path && item.kind === 'directory');
            return (folder ? this.uploads.canUploadInto(folder) : this.config.can(Rights.uploadFiles))
                ? { path, element: target }
                : null;
        }
        const page = event.target instanceof Element ? event.target.closest<HTMLElement>('main.page') : null;
        return page && this.uploads.canUploadInto() ? { path: this.store.route().path, element: page } : null;
    }

    /** The place of the folder a drop target stands for: the library (null), or the connection listed. */
    private placeOf(target: HTMLElement): number | null {
        return target.hasAttribute('data-drop-library') ? null : this.places.here();
    }

    /** The folder a drop target stands for: `DROP_TARGET` finds only elements with a `data-drop`. */
    private dropPath(target: HTMLElement): string {
        return target.getAttribute('data-drop') ?? '';
    }

    private dropTarget(event: DragEvent): HTMLElement | null {
        return event.target instanceof Element ? event.target.closest<HTMLElement>(DROP_TARGET) : null;
    }

    /**
     * The session may drop into `target`: listed folders by their access, the folders of the location bar by the
     * space's rights (the server checks again).
     */
    private allowed(target: HTMLElement, kind: 'move' | 'copy'): boolean {
        const path = this.dropPath(target);
        const folder: LibraryItem | undefined = this.store
            .items()
            .find((item) => item.path === path && item.kind === 'directory');
        return folder ? this.transfers.canInto(kind, folder) : this.transfers.allows(kind);
    }

    private highlight(target: HTMLElement | null): void {
        if (this.lit === target) return;
        this.lit?.classList.remove('drop-over');
        target?.classList.add('drop-over');
        this.lit = target;
    }
}

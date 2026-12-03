import { inject, Injectable } from '@angular/core';
import { LibraryItem } from '../core/models/models';
import { parentPath } from '../core/paths';
import { Rights } from '../core/rights';
import { FileActions } from '../files/commands/file-actions';
import { FileTransfers } from '../files/transfers/file-transfers';
import { ItemMenu } from '../files/commands/item-menu';
import { Dialogs } from './dialogs.service';
import { focusedListItem, focusItem, listedItems, MOVE_KEYS, neighbour } from './items/listing-keys';
import { ListingStore } from './listing.store';
import { Popovers } from './topbar/popovers.service';

/**
 * The keys of the listing page (LibraryPageComponent): selecting, the clipboard of items, new folder, delete,
 * properties, rename, search and its help, the parent and sibling folders, Escape. Keys typed in a field are left to
 * it.
 */
@Injectable()
export class LibraryPageKeys {
    private readonly store = inject(ListingStore);
    private readonly popovers = inject(Popovers);
    private readonly dialogs = inject(Dialogs);
    private readonly menu = inject(ItemMenu);
    private readonly fileActions = inject(FileActions);
    private readonly transfers = inject(FileTransfers);

    /** A key pressed on the page; `focusSearch` puts the focus in the search box (/). */
    onKeydown(event: KeyboardEvent, focusSearch: () => void): void {
        // A selection checkbox is an input, but not one being typed in.
        if ((event.target as Element).closest?.('input:not([type="checkbox"]), select, textarea, dialog')) return;
        if (this.selectAllByKey(event) || this.onListingKey(event) || this.clipboardByKey(event)) return;
        if (this.newFolderByKey(event) || event.ctrlKey || event.metaKey) return;
        if (event.key === 'Delete' && !event.altKey) this.deleteByKey(event);
        // Properties: Alt+Enter as in Explorer.
        else if (event.key === 'Enter' && event.altKey && !event.shiftKey) this.propertiesByKey(event);
        else if (event.key === 'F2') this.renameByKey(event);
        else this.onPlaceKey(event, focusSearch);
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
    private onPlaceKey(event: KeyboardEvent, focusSearch: () => void): void {
        const { path, q } = this.store.route();
        const siblings = this.store.siblings();
        if (event.key === '/') {
            event.preventDefault();
            focusSearch();
        } else if (event.key === '?') {
            event.preventDefault();
            this.dialogs.searchHelp()?.open();
        } else if ((event.key === 'Backspace' || (event.altKey && event.key === 'ArrowUp')) && !q && path) {
            event.preventDefault();
            if (!this.store.passesThrough(parentPath(path))) this.store.navigate({ path: parentPath(path) });
        } else if ((event.key === '[' || event.key === ']') && !q && siblings) {
            const sibling = event.key === '[' ? siblings.previous : siblings.next;
            if (sibling) this.store.navigate({ path: sibling.path });
        } else if (event.key === 'Escape') {
            if (this.popovers.open()) this.popovers.close();
            else this.store.clearSelection();
        }
    }
}

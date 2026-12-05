import { inject, Injectable } from '@angular/core';
import { LibraryItem } from '../../core/models/models';
import { FileActions } from '../../files/commands/file-actions';
import { ItemMenu } from '../../files/commands/item-menu';
import { FileTransfers } from '../../files/transfers/file-transfers';
import { Dialogs } from '../dialogs.service';
import { FileMarks } from '../marks/file-marks.service';

/**
 * The listing's keys for the file shown in the viewer, as the listing has them for an item (library-page-keys.ts):
 * Delete (Shift+Delete: for good), F2 to rename, Ctrl+X and Ctrl+C to keep it for a paste, Alt+Enter for its
 * properties; and the viewer's own H (favourite) and 0 to 5 (rating: `FileMarks.runKey`). They act on the file shown,
 * never on the listing's selection, and only where the rights allow.
 */
@Injectable({ providedIn: 'root' })
export class ViewerItemKeys {
    private readonly fileActions = inject(FileActions);
    private readonly menu = inject(ItemMenu);
    private readonly transfers = inject(FileTransfers);
    private readonly dialogs = inject(Dialogs);
    private readonly marks = inject(FileMarks);

    /** Runs the key `event` on `item`; false when it isn't one of these keys, or does nothing now. */
    run(event: KeyboardEvent, item: LibraryItem): boolean {
        const ctrl = event.ctrlKey || event.metaKey;
        if (ctrl) return !event.altKey && !event.shiftKey && this.clipboard(event.key.toLowerCase(), item);
        if (event.key === 'Delete' && !event.altKey) return this.fileActions.delete([item], event.shiftKey);
        if (event.key === 'Enter' && event.altKey && !event.shiftKey) return this.properties(item);
        if (event.key === 'F2' && !event.altKey && !event.shiftKey) return this.rename(item);
        return this.marks.runKey(event, item);
    }

    /** Ctrl+X, Ctrl+C: keeps the file to move or copy it with a paste (the browser's copy while text is selected). */
    private clipboard(key: string, item: LibraryItem): boolean {
        if ((key !== 'x' && key !== 'c') || String(window.getSelection() ?? '')) return false;
        return this.transfers.keep(key === 'x' ? 'move' : 'copy', [item]);
    }

    private properties(item: LibraryItem): boolean {
        if (!this.menu.canSeeProperties()) return false;
        void this.dialogs.properties()?.open(item);
        return true;
    }

    private rename(item: LibraryItem): boolean {
        if (!this.menu.canRename(item)) return false;
        this.dialogs.name()?.rename(item);
        return true;
    }
}

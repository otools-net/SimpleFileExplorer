import { inject, Injectable } from '@angular/core';
import { LibraryItem } from '../../core/models/models';
import { pressed } from '../../keys/key-binding';
import { FileActions } from '../../files/commands/file-actions';
import { ItemMenu } from '../../files/commands/item-menu';
import { FileTransfers } from '../../files/transfers/file-transfers';
import { Dialogs } from '../dialogs.service';
import { FileMarks } from '../marks/file-marks.service';
import { VIEWER_KEYS } from './viewer-key-bindings';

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
        if (pressed(event, VIEWER_KEYS.cut)) return this.clipboard('move', item);
        if (pressed(event, VIEWER_KEYS.copy)) return this.clipboard('copy', item);
        if (event.ctrlKey || event.metaKey) return false;
        if (pressed(event, VIEWER_KEYS.delete) || pressed(event, VIEWER_KEYS.deleteForGood))
            return this.fileActions.delete([item], event.shiftKey);
        if (pressed(event, VIEWER_KEYS.properties)) return this.properties(item);
        if (pressed(event, VIEWER_KEYS.rename)) return this.rename(item);
        return this.marks.runKey(event, item);
    }

    /** Ctrl+X, Ctrl+C: keeps the file to move or copy it with a paste (the browser's copy while text is selected). */
    private clipboard(kind: 'move' | 'copy', item: LibraryItem): boolean {
        if (String(window.getSelection() ?? '')) return false;
        return this.transfers.keep(kind, [item]);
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

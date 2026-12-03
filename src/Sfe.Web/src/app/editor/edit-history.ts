import { computed, signal } from '@angular/core';
import { describeEdit, EditOperation } from './edits';
import { redoHint, undoHint } from './editor-texts';

/**
 * The picture editor's edits, in order, and those taken back by Undo, which Redo brings back until a new edit is made.
 * The picture shown is the original with `operations()` applied in turn.
 */
export class EditHistory {
    readonly operations = signal<EditOperation[]>([]);
    /** Taken back by Undo, the last one first to come back. */
    private readonly undone = signal<EditOperation[]>([]);

    readonly canUndo = computed(() => this.operations().length > 0);
    readonly canRedo = computed(() => this.undone().length > 0);
    /** "Undo: Crop to 800 × 600 (Ctrl+Z)." */
    readonly undoHint = computed(() => undoHint(lastOf(this.operations())));
    readonly redoHint = computed(() => redoHint(lastOf(this.undone())));

    /** A new edit: Redo has nothing left to bring back. */
    add(operation: EditOperation): void {
        this.operations.update((list) => [...list, operation]);
        this.undone.set([]);
    }

    /** The last edit taken back; false when there is none. */
    undo(): boolean {
        const list = this.operations();
        if (!list.length) return false;
        this.operations.set(list.slice(0, -1));
        this.undone.update((undone) => [...undone, list[list.length - 1]]);
        return true;
    }

    /** The last edit taken back made again; false when there is none. */
    redo(): boolean {
        const undone = this.undone();
        if (!undone.length) return false;
        this.undone.set(undone.slice(0, -1));
        this.operations.update((list) => [...list, undone[undone.length - 1]]);
        return true;
    }

    /** A new picture, or the edits saved: nothing to undo or redo. */
    clear(): void {
        this.operations.set([]);
        this.undone.set([]);
    }
}

function lastOf(list: readonly EditOperation[]): string | null {
    return list.length ? describeEdit(list[list.length - 1]) : null;
}

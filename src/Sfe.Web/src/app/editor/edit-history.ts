import { computed, signal } from '@angular/core';
import { describeEdit, EditOperation } from './edits';
import { redoHint, undoHint } from './editor-texts';

/** A change of the list of edits: the list before it (Undo goes back to it), and its name ("Arrow moved"). */
interface Step {
    list: EditOperation[];
    label: string;
}

/**
 * The picture editor's edits, in order, and every change made to that list: an edit added, or one already made moved,
 * changed or deleted (the select tool). Undo goes back one change, Redo makes it again until a new change is made.
 * The picture shown is the original with `operations()` applied in turn.
 */
export class EditHistory {
    readonly operations = signal<EditOperation[]>([]);
    /** The changes made, the last one at the end, each with the list as it was before it. */
    private readonly past = signal<Step[]>([]);
    /** The changes Undo took back, the last one taken back at the end, each with the list as it was after it. */
    private readonly future = signal<Step[]>([]);

    readonly canUndo = computed(() => this.past().length > 0);
    readonly canRedo = computed(() => this.future().length > 0);
    /** "Undo: Crop to 800 × 600 (Ctrl+Z)." */
    readonly undoHint = computed(() => undoHint(this.past().at(-1)?.label ?? null));
    readonly redoHint = computed(() => redoHint(this.future().at(-1)?.label ?? null));

    /** A new edit, at the end. */
    add(operation: EditOperation): void {
        this.change([...this.operations(), operation], describeEdit(operation));
    }

    /** The edit at `index` replaced by `operation` (moved, changed), or taken out (null); `label` names the change. */
    replace(index: number, operation: EditOperation | null, label: string): void {
        const list = [...this.operations()];
        if (!list[index]) return;
        if (operation) list[index] = operation;
        else list.splice(index, 1);
        this.change(list, label);
    }

    /** The last change taken back; false when there is none. */
    undo(): boolean {
        const step = this.past().at(-1);
        if (!step) return false;
        this.past.update((past) => past.slice(0, -1));
        this.future.update((future) => [...future, { list: this.operations(), label: step.label }]);
        this.operations.set(step.list);
        return true;
    }

    /** The last change taken back made again; false when there is none. */
    redo(): boolean {
        const step = this.future().at(-1);
        if (!step) return false;
        this.future.update((future) => future.slice(0, -1));
        this.past.update((past) => [...past, { list: this.operations(), label: step.label }]);
        this.operations.set(step.list);
        return true;
    }

    /** A new picture, or the edits saved: nothing to undo or redo. */
    clear(): void {
        this.operations.set([]);
        this.past.set([]);
        this.future.set([]);
    }

    private change(list: EditOperation[], label: string): void {
        this.past.update((past) => [...past, { list: this.operations(), label }]);
        this.future.set([]);
        this.operations.set(list);
    }
}

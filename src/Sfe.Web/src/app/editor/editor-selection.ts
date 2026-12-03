import { computed, signal } from '@angular/core';
import { DrawTool } from './draw-tool';
import { EditHistory } from './edit-history';
import { Size, TextOperation, ToolId } from './edits';
import { changeLabel, Drawn, firstMovable, isDrawn } from './selection';

/** What the selection reads of the editor, and what it asks the editor to do. */
export interface EditorSelectionHost {
    history: EditHistory;
    drawTool: DrawTool;
    size(): Size;
    /** Draws the picture again, without the edit at `hidden` (being dragged or edited). */
    render(hidden?: number): void;
    useTool(tool: ToolId): void;
    /** Opens the text tool's box on `text`, to change it. */
    editText(text: TextOperation): void;
}

/**
 * The select tool's state in the picture editor: the edit selected (among those drawn since the last crop or turn),
 * and the changes made to it, each one step of the history that Undo takes back: moved or reshaped
 * (`SelectLayerComponent`), restyled from the options bar, deleted (Delete), or its text changed (a double click,
 * then the text tool's box).
 */
export class EditorSelection {
    readonly selected = signal<number | null>(null);
    /** The first edit that can be selected. */
    readonly from = computed(() => firstMovable(this.host.history.operations()));
    readonly operation = computed((): Drawn | null => {
        const index = this.selected();
        const operation = index === null ? undefined : this.host.history.operations()[index];
        return isDrawn(operation) ? operation : null;
    });
    /** A text being changed in the text tool's box: its place in the list. */
    private editing: number | null = null;

    constructor(private readonly host: EditorSelectionHost) {}

    /** Picked on the picture: its colour, width... become the options bar's. */
    select(index: number | null): void {
        this.selected.set(index);
        const operation = this.operation();
        if (operation) this.host.drawTool.adopt(operation, this.host.size());
    }

    clear(): void {
        this.selected.set(null);
        this.editing = null;
    }

    /** A drag ended: the edit moved or reshaped is one change; called off, the picture is drawn as it was. */
    dropped(index: number, operation: Drawn | null, change: 'moved' | 'changed'): void {
        const before = this.host.history.operations()[index];
        if (operation && isDrawn(before)) this.host.history.replace(index, operation, changeLabel(before, change));
        this.host.render();
    }

    /** The options bar changed: the edit selected takes the new colour, width or size. */
    restyle(): void {
        const index = this.selected();
        const operation = this.operation();
        if (index === null || !operation) return;
        const restyled = this.host.drawTool.restyle(operation, this.host.size());
        if (JSON.stringify(restyled) === JSON.stringify(operation)) return;
        this.host.history.replace(index, restyled, changeLabel(operation, 'changed'));
        this.host.render();
    }

    /** Delete: the edit selected is taken out. False when none is selected. */
    delete(): boolean {
        const index = this.selected();
        const operation = this.operation();
        if (index === null || !operation) return false;
        this.selected.set(null);
        this.host.history.replace(index, null, changeLabel(operation, 'deleted'));
        this.host.render();
        return true;
    }

    /** A double click on a text: the text tool opens on it, the picture shown without it meanwhile. */
    editText(index: number): void {
        const text = this.host.history.operations()[index];
        if (text?.kind !== 'text') return;
        this.select(index);
        this.editing = index;
        this.host.useTool('text');
        this.host.render(index);
        this.host.editText(text);
    }

    /**
     * The text tool placed a text: the text being changed becomes it (or, emptied, is deleted). False when no text was
     * being changed: it is a new edit.
     */
    textWritten(text: TextOperation | null): boolean {
        const index = this.editing;
        if (index === null) return false;
        this.editing = null;
        const before = this.host.history.operations()[index];
        if (before?.kind === 'text')
            this.host.history.replace(index, text, changeLabel(before, text ? 'changed' : 'deleted'));
        this.host.render();
        return true;
    }

    /** The text tool's box was closed with Esc: the text being changed stays as it was. */
    textDropped(): void {
        if (this.editing === null) return;
        this.editing = null;
        this.host.render();
    }
}

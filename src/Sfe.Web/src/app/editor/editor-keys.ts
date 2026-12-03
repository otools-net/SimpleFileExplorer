import { EDITOR_TOOLS, ToolId } from './edits';

/** What the picture editor's keys do (`ImageEditorDialog`). */
export interface EditorKeyActions {
    /** The picture is loaded: the tools and the zoom can be used. */
    ready(): boolean;
    /** Ctrl+S: Save over the original when it may be, else (or with Shift) Save a copy. */
    save(copy: boolean): void;
    undo(): void;
    redo(): void;
    /** The crop frame leaves part of the picture out: Enter applies it. */
    pendingCrop(): boolean;
    applyCrop(): void;
    /** The crop's ratio can be turned round (X). */
    canFlipAspect(): boolean;
    flipAspect(): void;
    zoomIn(): void;
    zoomOut(): void;
    fit(): void;
    useTool(tool: ToolId): void;
    /** Delete or Backspace: the edit selected goes; false when none is. */
    deleteSelected(): boolean;
}

/**
 * Runs the editor's shortcut for `event`: Ctrl+S saves, Ctrl+Z undoes, Ctrl+Y or Ctrl+Shift+Z redoes, Enter applies a
 * crop, and alone (not in a field): + − 0 zoom, X turns the crop's ratio round, Delete takes the edit selected out, a
 * tool's letter picks it. Returns whether the key was used; the event is left as it is otherwise.
 */
export function runEditorKey(event: KeyboardEvent, actions: EditorKeyActions): boolean {
    const target = event.target as Element;
    const typing = Boolean(target.matches?.('input, select, textarea, [contenteditable]'));
    const command = event.ctrlKey || event.metaKey;
    const key = event.key.toLowerCase();
    if (command && key === 's') actions.save(event.shiftKey);
    else if (command && ((key === 'z' && event.shiftKey) || key === 'y') && !typing) actions.redo();
    else if (command && key === 'z' && !typing) actions.undo();
    else if (event.key === 'Enter' && !target.closest?.('button, textarea') && actions.pendingCrop()) {
        // In a number field, Enter commits the number first (its change event), then applies.
        (target as HTMLElement).blur?.();
        actions.applyCrop();
    } else if (command || event.altKey || typing || !actions.ready() || !letterKey(key, actions)) return false;
    return true;
}

/** A key alone: the zoom, the crop's ratio turned round, or a tool picked. */
function letterKey(key: string, actions: EditorKeyActions): boolean {
    if (key === '+' || key === '=') actions.zoomIn();
    else if (key === '-' || key === '−') actions.zoomOut();
    else if (key === '0') actions.fit();
    else if (key === 'x' && actions.canFlipAspect()) actions.flipAspect();
    else if (key === 'delete' || key === 'backspace') return actions.deleteSelected();
    else {
        const tool = EDITOR_TOOLS.find((each) => each.key.toLowerCase() === key);
        if (!tool) return false;
        actions.useTool(tool.id);
    }
    return true;
}

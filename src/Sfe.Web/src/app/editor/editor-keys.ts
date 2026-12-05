import { isKeyOf, pressed } from '../keys/key-binding';
import { EDITOR_KEYS } from './editor-key-bindings';
import { EDITOR_TOOLS, ToolId } from './edits';

/** What the picture editor's keys do (`ImageEditorDialog`). */
export interface EditorKeyActions {
    /** The picture is loaded: the tools and the zoom can be used. */
    ready(): boolean;
    /** Ctrl+S saves a copy; Ctrl+Shift+S (`over`) saves over the original when it may be. */
    save(over: boolean): void;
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
 * Runs the editor's shortcut for `event` (`EDITOR_KEYS`): Ctrl+S saves, Ctrl+Z undoes, Ctrl+Y or Ctrl+Shift+Z redoes,
 * Enter applies a crop, and alone (not in a field): + − 0 zoom, X turns the crop's ratio round, Delete takes the edit
 * selected out, a tool's letter picks it. Returns whether the key was used; the event is left as it is otherwise.
 */
export function runEditorKey(event: KeyboardEvent, actions: EditorKeyActions): boolean {
    const target = event.target as Element;
    const typing = Boolean(target.matches?.('input, select, textarea, [contenteditable]'));
    const command = event.ctrlKey || event.metaKey;
    const key = event.key.toLowerCase();
    if (pressed(event, EDITOR_KEYS.saveCopy) || pressed(event, EDITOR_KEYS.saveOver)) actions.save(event.shiftKey);
    else if (pressed(event, EDITOR_KEYS.redo) && !typing) actions.redo();
    else if (pressed(event, EDITOR_KEYS.undo) && !typing) actions.undo();
    else if (appliesCrop(event, target, actions)) {
        // In a number field, Enter commits the number first (its change event), then applies.
        (target as HTMLElement).blur?.();
        actions.applyCrop();
    } else if (command || event.altKey || typing || !actions.ready() || !letterKey(key, actions)) return false;
    return true;
}

/** Enter applies a pending crop, unless a button or a text field takes it. */
function appliesCrop(event: KeyboardEvent, target: Element, actions: EditorKeyActions): boolean {
    return pressed(event, EDITOR_KEYS.applyCrop) && !target.closest?.('button, textarea') && actions.pendingCrop();
}

/** A key alone: the zoom, the crop's ratio turned round, or a tool picked. */
function letterKey(key: string, actions: EditorKeyActions): boolean {
    if (isKeyOf(key, EDITOR_KEYS.zoomIn)) actions.zoomIn();
    else if (isKeyOf(key, EDITOR_KEYS.zoomOut)) actions.zoomOut();
    else if (isKeyOf(key, EDITOR_KEYS.fit)) actions.fit();
    else if (isKeyOf(key, EDITOR_KEYS.flipAspect) && actions.canFlipAspect()) actions.flipAspect();
    else if (isKeyOf(key, EDITOR_KEYS.deleteEdit)) return actions.deleteSelected();
    else {
        const tool = EDITOR_TOOLS.find((each) => each.key.toLowerCase() === key);
        if (!tool || !isKeyOf(key, EDITOR_KEYS.tool)) return false;
        actions.useTool(tool.id);
    }
    return true;
}

import { KeyRegistry } from '../keys/key-binding';
import { EDITOR_TOOLS } from './edits';

/** The keys of the picture editor (`runEditorKey`); a tool's letter is its `EditorTool.key`. */
export const EDITOR_KEYS = {
    /** Saves over the original when it may, else a copy. */
    save: { keys: ['s'], mod: true, shift: false },
    saveCopy: { keys: ['s'], mod: true, shift: true },
    undo: { keys: ['z'], mod: true, shift: false },
    redo: { keys: ['y'], mod: true, or: { keys: ['z'], mod: true, shift: true } },
    applyCrop: { keys: ['enter'] },
    zoomIn: { keys: ['+', '='], mod: false, alt: false },
    zoomOut: { keys: ['-', '−'], mod: false, alt: false },
    fit: { keys: ['0'], mod: false, alt: false },
    flipAspect: { keys: ['x'], mod: false, alt: false },
    deleteEdit: { keys: ['delete', 'backspace'], mod: false, alt: false },
    tool: { keys: EDITOR_TOOLS.map((tool) => tool.key.toLowerCase()), mod: false, alt: false },
} as const satisfies KeyRegistry;

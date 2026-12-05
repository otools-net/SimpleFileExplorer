import { KeyRegistry } from '../keys/key-binding';
import { EDITOR_TOOLS } from './edits';

/** The keys of the picture editor (`runEditorKey`); a tool's letter is its `EditorTool.key`. */
export const EDITOR_KEYS = {
    /** Saves over the original when it may, else a copy. */
    save: { keys: ['s'], alt: 'any', mod: true, shift: false },
    saveCopy: { keys: ['s'], alt: 'any', mod: true, shift: true },
    undo: { keys: ['z'], alt: 'any', mod: true, shift: false },
    redo: { keys: ['y'], alt: 'any', mod: true, or: { keys: ['z'], alt: 'any', mod: true, shift: true } },
    applyCrop: { keys: ['enter'], alt: 'any', mod: 'any' },
    zoomIn: { keys: ['+', '='] },
    zoomOut: { keys: ['-', '−'] },
    fit: { keys: ['0'] },
    flipAspect: { keys: ['x'] },
    deleteEdit: { keys: ['delete', 'backspace'] },
    tool: { keys: EDITOR_TOOLS.map((tool) => tool.key.toLowerCase()) },
} as const satisfies KeyRegistry;

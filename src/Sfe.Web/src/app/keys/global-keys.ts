import { KeyRegistry } from './key-binding';

/** The keys of every page (`App`, `ContextMenu`). */
export const GLOBAL_KEYS = {
    /** Ctrl+Z: the tab's latest action undone (`UndoHistory`), outside fields and dialogs. */
    undo: { keys: ['z'], mod: true, shift: false },
    /** The focused element's menu: the ContextMenu key, or Shift+F10. */
    menu: { keys: ['contextmenu'], alt: 'any', mod: 'any', or: { keys: ['f10'], shift: true } },
} as const satisfies KeyRegistry;

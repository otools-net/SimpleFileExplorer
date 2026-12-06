import { KeyRegistry } from '../../keys/key-binding';

/**
 * The keys of the folder tree (`folder-tree-keys.ts`), once one of its folders has the focus: the arrows go through
 * the folders shown and open or close them, Enter lists the folder. Without Ctrl, Alt or Shift: those stay the
 * page's.
 */
export const TREE_KEYS = {
    previous: { keys: ['arrowup'], shift: false },
    next: { keys: ['arrowdown'], shift: false },
    /** Opens the folder, or goes to its first sub-folder when it is open. */
    open: { keys: ['arrowright'], shift: false },
    /** Closes the folder, or goes to its parent when it is closed. */
    close: { keys: ['arrowleft'], shift: false },
    first: { keys: ['home'], shift: false },
    last: { keys: ['end'], shift: false },
    show: { keys: ['enter'], shift: false },
} as const satisfies KeyRegistry;

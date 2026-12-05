import { KeyRegistry } from '../../keys/key-binding';
import { READING_KEYS } from '../reading/reading-key-bindings';

/** The keys of a text file in the viewer (`TextSession.handleKey`, `TextViewComponent`) and its editor. */
export const TEXT_KEYS = {
    edit: { keys: ['e'], mod: false, alt: false, shift: false },
    save: { keys: ['s'], mod: true, alt: false, shift: false },
    saveCopy: { keys: ['s'], mod: true, alt: false, shift: true },
    find: { keys: ['f'], mod: true, alt: false, shift: false },
    goToLine: { keys: ['g'], mod: true, alt: true, shift: false },
    /** CodeMirror's own keys of its find panel. */
    findNext: { keys: ['f3'], shift: false, or: { keys: ['g'], mod: true, shift: false }, listedOnly: true },
    findPrevious: { keys: ['f3'], shift: true, or: { keys: ['g'], mod: true, shift: true }, listedOnly: true },
    ...READING_KEYS,
} as const satisfies KeyRegistry;

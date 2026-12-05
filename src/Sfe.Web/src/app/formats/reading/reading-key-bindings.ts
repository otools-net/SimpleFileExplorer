import { KeyRegistry } from '../../keys/key-binding';

/** The keys of the documents' text size (`textSizeStep`), with the cursor in the text. */
export const READING_KEYS = {
    larger: { keys: ['=', '+'], mod: true, shown: '=' },
    smaller: { keys: ['-', '_'], mod: true, shown: '−' },
    resetSize: { keys: ['0'], mod: true },
} as const satisfies KeyRegistry;

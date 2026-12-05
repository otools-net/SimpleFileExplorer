import { KeyRegistry } from '../../keys/key-binding';

/** The keys of the documents' text size (`textSizeStep`), with the cursor in the text. */
export const READING_KEYS = {
    larger: { keys: ['=', '+'], mod: true, alt: false },
    smaller: { keys: ['-', '_'], mod: true, alt: false },
    resetSize: { keys: ['0'], mod: true, alt: false },
} as const satisfies KeyRegistry;

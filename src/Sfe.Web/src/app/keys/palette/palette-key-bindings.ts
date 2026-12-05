import { KeyRegistry } from '../key-binding';

/** The keys of the command palette's box (`CommandPaletteComponent`); Esc closes it (the dialog's own). */
export const PALETTE_KEYS = {
    down: { keys: ['arrowdown'] },
    up: { keys: ['arrowup'] },
    run: { keys: ['enter'] },
    close: { keys: ['escape'], listedOnly: true },
} as const satisfies KeyRegistry;

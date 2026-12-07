import { KeyRegistry } from '../../keys/key-binding';

/** The mini player's keys, on every page while it shows, outside text fields and dialogs (`MiniPlayerComponent`). */
export const MINI_PLAYER_KEYS = {
    playPause: { keys: ['p'], shift: true },
    previous: { keys: ['<'] },
    next: { keys: ['>'] },
    queue: { keys: ['q'], shift: true },
    /** While the queue is open. */
    closeQueue: { keys: ['escape'] },
} as const satisfies KeyRegistry;

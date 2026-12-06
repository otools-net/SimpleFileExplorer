import { KeyRegistry } from '../../keys/key-binding';

/** The keys of the timeline view (`TimelineComponent`): moving by month and by year. Not while typing in a field. */
export const TIMELINE_KEYS = {
    newerMonth: { keys: [','] },
    olderMonth: { keys: ['.'] },
    newerYear: { keys: ['<'] },
    olderYear: { keys: ['>'] },
} as const satisfies KeyRegistry;

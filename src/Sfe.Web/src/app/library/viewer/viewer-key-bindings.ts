import { KeyRegistry } from '../../keys/key-binding';
import { LISTING_KEYS } from '../listing-key-bindings';

/**
 * The keys of the viewer (`runViewerKey`, `ViewerItemKeys`, `FileMarks.runKey`). A video's or an audio file's player
 * (`PLAYER_KEYS`) and the slideshow (`SLIDESHOW_KEYS`) take theirs first.
 */
export const VIEWER_KEYS = {
    previous: { keys: ['arrowleft'], alt: 'any', mod: 'any' },
    next: { keys: ['arrowright'], alt: 'any', mod: 'any' },
    /** Fits a zoomed picture back; else the dialog closes (its own Esc). */
    close: { keys: ['escape'], alt: 'any', mod: 'any' },
    zoom: { keys: ['z'] },
    popOut: { keys: ['w'] },
    tags: { keys: ['t'] },
    edit: { keys: ['e'] },
    slideshow: { keys: ['p'] },
    favourite: { keys: ['h'], shift: false },
    rate: { keys: ['1', '2', '3', '4', '5'], shift: false, shown: '1–5' },
    unrate: { keys: ['0'], shift: false },
    cut: LISTING_KEYS.cut,
    copy: LISTING_KEYS.copy,
    delete: LISTING_KEYS.delete,
    deleteForGood: LISTING_KEYS.deleteForGood,
    /** Alt+Enter, as in Explorer. */
    properties: { keys: ['enter'], alt: true, shift: false },
    rename: { keys: ['f2'], shift: false },
} as const satisfies KeyRegistry;

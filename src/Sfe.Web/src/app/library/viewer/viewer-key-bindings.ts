import { KeyRegistry } from '../../keys/key-binding';
import { LISTING_KEYS } from '../listing-key-bindings';

/**
 * The keys of the viewer (`runViewerKey`, `ViewerItemKeys`, `FileMarks.runKey`). A video's or an audio file's player
 * (`PLAYER_KEYS`) and the slideshow (`SLIDESHOW_KEYS`) take theirs first.
 */
export const VIEWER_KEYS = {
    previous: { keys: ['arrowleft'] },
    next: { keys: ['arrowright'] },
    /** Fits a zoomed picture back; else the dialog closes (its own Esc). */
    close: { keys: ['escape'] },
    zoom: { keys: ['z'], mod: false, alt: false },
    popOut: { keys: ['w'], mod: false, alt: false },
    tags: { keys: ['t'], mod: false, alt: false },
    edit: { keys: ['e'], mod: false, alt: false },
    slideshow: { keys: ['p'], mod: false, alt: false },
    favourite: { keys: ['h'], mod: false, shift: false, alt: false },
    rate: { keys: ['1', '2', '3', '4', '5'], mod: false, shift: false, alt: false, shown: '1–5' },
    unrate: { keys: ['0'], mod: false, shift: false, alt: false },
    cut: LISTING_KEYS.cut,
    copy: LISTING_KEYS.copy,
    delete: LISTING_KEYS.delete,
    deleteForGood: LISTING_KEYS.deleteForGood,
    properties: LISTING_KEYS.properties,
    rename: { keys: ['f2'], mod: false, alt: false, shift: false },
} as const satisfies KeyRegistry;

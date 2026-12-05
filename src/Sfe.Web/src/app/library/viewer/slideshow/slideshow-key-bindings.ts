import { KeyRegistry } from '../../../keys/key-binding';

/** The keys of the slideshow while it plays (`SlideshowComponent.handleKey`), before the viewer's. */
export const SLIDESHOW_KEYS = {
    pause: { keys: [' '], mod: false, alt: false },
    previous: { keys: ['arrowleft'], mod: false, alt: false },
    next: { keys: ['arrowright'], mod: false, alt: false },
    stop: { keys: ['escape', 'p'], mod: false, alt: false },
} as const satisfies KeyRegistry;

import { KeyRegistry } from '../../../keys/key-binding';

/** The keys of the slideshow while it plays (`SlideshowComponent.handleKey`), before the viewer's. */
export const SLIDESHOW_KEYS = {
    pause: { keys: [' '] },
    previous: { keys: ['arrowleft'] },
    next: { keys: ['arrowright'] },
    stop: { keys: ['escape', 'p'] },
} as const satisfies KeyRegistry;

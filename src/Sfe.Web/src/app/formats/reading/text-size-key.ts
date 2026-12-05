import { pressed } from '../../keys/key-binding';
import { READING_KEYS } from './reading-key-bindings';

/**
 * Ctrl+= / Ctrl+− / Ctrl+0 (⌘ on a Mac) inside a text view: the step of the text's size it asks for (0: back to the
 * default), rather than the whole page's zoom; null for another key, with Alt, or a key already handled.
 */
export function textSizeStep(event: KeyboardEvent): -1 | 0 | 1 | null {
    if (event.defaultPrevented) return null;
    if (pressed(event, READING_KEYS.larger)) return 1;
    if (pressed(event, READING_KEYS.smaller)) return -1;
    return pressed(event, READING_KEYS.resetSize) ? 0 : null;
}

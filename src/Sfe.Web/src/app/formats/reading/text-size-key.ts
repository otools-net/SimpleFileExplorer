/**
 * Ctrl+= / Ctrl+− / Ctrl+0 (⌘ on a Mac) inside a text view: the step of the text's size it asks for (0: back to the
 * default), rather than the whole page's zoom; null for another key, with Alt, or a key already handled.
 */
export function textSizeStep(event: KeyboardEvent): -1 | 0 | 1 | null {
    if (!(event.ctrlKey || event.metaKey) || event.altKey || event.defaultPrevented) return null;
    if (event.key === '=' || event.key === '+') return 1;
    if (event.key === '-' || event.key === '_') return -1;
    return event.key === '0' ? 0 : null;
}

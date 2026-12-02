/**
 * The browser's own menu is kept: with Shift (on purpose), in a text field (spelling, paste), and on selected text
 * (copy it).
 */
export function keepsBrowserMenu(event: MouseEvent): boolean {
    if (event.shiftKey) return true;
    const target = event.target instanceof Element ? event.target : null;
    if (target && isTextField(target)) return true;
    const selection = typeof getSelection === 'function' ? getSelection() : null;
    if (target && selection && !selection.isCollapsed && selection.toString().trim())
        for (let i = 0; i < selection.rangeCount; i++) if (selection.getRangeAt(i).intersectsNode(target)) return true;
    return false;
}

/**
 * The link around `target` matching `selector` that leads somewhere else: not one to a place in the same page, nor a
 * download, nor a script.
 */
export function linkAt(target: EventTarget | null, selector: string): HTMLAnchorElement | null {
    const link = target instanceof Element ? target.closest<HTMLAnchorElement>(selector) : null;
    const href = link?.getAttribute('href') ?? '';
    if (!link || !href || href.startsWith('#') || link.hasAttribute('download') || !/^https?:$/.test(link.protocol))
        return null;
    return link;
}

/** Inputs taking text (not check boxes or buttons), text areas and editable content (CodeMirror). */
const textInputs = new Set([
    '',
    'text',
    'search',
    'url',
    'email',
    'password',
    'number',
    'tel',
    'date',
    'datetime-local',
    'month',
    'week',
    'time',
]);

/** `element` is in a field taking text: an input of text, a text area or editable content. */
export function isTextField(element: Element): boolean {
    const field = element.closest('input, textarea, [contenteditable]');
    if (!field) return false;
    if (field instanceof HTMLInputElement) return textInputs.has((field.getAttribute('type') ?? '').toLowerCase());
    if (field instanceof HTMLTextAreaElement) return true;
    return field.getAttribute('contenteditable') !== 'false';
}

/** The menu event comes from a finger: a long press (Chrome tells it; others, by a screen without a mouse). */
export function fromTouch(event: MouseEvent): boolean {
    const pointer = (event as Partial<PointerEvent>).pointerType;
    if (pointer) return pointer === 'touch';
    return typeof matchMedia === 'function' && matchMedia('(hover: none) and (pointer: coarse)').matches;
}

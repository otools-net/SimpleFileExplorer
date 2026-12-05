import { TestBed } from '@angular/core/testing';
import { Shortcuts } from './shortcuts.service';

/** A key pressed on `target` (the page's body by default), as the root component sees it. */
function press(shortcuts: Shortcuts, init: KeyboardEventInit, target: Element = document.body): boolean {
    let used = false;
    const listen = (event: Event) => (used = shortcuts.run(event as KeyboardEvent));
    document.addEventListener('keydown', listen);
    target.dispatchEvent(new KeyboardEvent('keydown', { bubbles: true, cancelable: true, ...init }));
    document.removeEventListener('keydown', listen);
    return used;
}

function add(html: string): HTMLElement {
    const holder = document.createElement('div');
    holder.innerHTML = html;
    document.body.append(holder);
    return holder.firstElementChild as HTMLElement;
}

describe('Shortcuts', () => {
    let shortcuts: Shortcuts;

    beforeEach(() => {
        shortcuts = TestBed.inject(Shortcuts);
        vi.spyOn(navigator, 'platform', 'get').mockReturnValue('Win32');
    });

    afterEach(() => {
        document.body.replaceChildren();
        vi.restoreAllMocks();
    });

    it('opens the sheet with ?, but not while typing in a field or an editor', () => {
        const field = add('<input type="text">');
        const editor = add('<div class="cm-editor"><div contenteditable="true"></div></div>');

        expect(press(shortcuts, { key: '?', shiftKey: true }, field)).toBe(false);
        expect(press(shortcuts, { key: '?', shiftKey: true }, editor.firstElementChild!)).toBe(false);
        expect(shortcuts.sheet()).toBe(false);
        expect(press(shortcuts, { key: '?', shiftKey: true })).toBe(true);
        expect(shortcuts.sheet()).toBe(true);
    });

    it('opens the palette with Ctrl+K, also from the search box, never inside an editor or a dialog', () => {
        const searchBox = add('<input type="search">');
        const textArea = add('<textarea></textarea>');

        expect(press(shortcuts, { key: 'k', ctrlKey: true }, textArea)).toBe(false);
        expect(press(shortcuts, { key: 'k', ctrlKey: true, shiftKey: true })).toBe(false);
        expect(press(shortcuts, { key: 'k', metaKey: true })).toBe(false);
        add('<dialog open></dialog>');
        expect(press(shortcuts, { key: 'k', ctrlKey: true })).toBe(false);
        document.querySelector('dialog')?.remove();
        expect(press(shortcuts, { key: 'k', ctrlKey: true }, searchBox)).toBe(true);
        expect(shortcuts.palette()).toBe(true);
    });

    it('takes ⌘K on a Mac, and leaves Ctrl+K to its text fields', () => {
        vi.spyOn(navigator, 'platform', 'get').mockReturnValue('MacIntel');

        expect(press(shortcuts, { key: 'k', ctrlKey: true })).toBe(false);
        expect(press(shortcuts, { key: 'k', metaKey: true })).toBe(true);
    });

    it('leaves a key that a view already used', () => {
        const event = new KeyboardEvent('keydown', { key: '?', cancelable: true });
        event.preventDefault();

        expect(shortcuts.run(event)).toBe(false);
    });
});

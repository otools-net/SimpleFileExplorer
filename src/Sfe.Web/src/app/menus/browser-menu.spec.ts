import { setMediaQuery } from '../../testing/fakes';
import { fromTouch, isTextField, linkAt } from './browser-menu';

function element(html: string, selector: string): Element {
    const holder = document.createElement('div');
    holder.innerHTML = html;
    return holder.querySelector(selector)!;
}

describe('the browser menu rules', () => {
    it('takes inputs of text, text areas and editable content as text fields, not check boxes or buttons', () => {
        expect(isTextField(element('<input id="t">', '#t'))).toBe(true);
        expect(isTextField(element('<input id="t" type="Search">', '#t'))).toBe(true);
        expect(isTextField(element('<input id="t" type="date">', '#t'))).toBe(true);
        expect(isTextField(element('<textarea id="t"></textarea>', '#t'))).toBe(true);
        expect(isTextField(element('<div contenteditable="true"><b id="t">x</b></div>', '#t'))).toBe(true);
        expect(isTextField(element('<input id="t" type="checkbox">', '#t'))).toBe(false);
        expect(isTextField(element('<input id="t" type="button">', '#t'))).toBe(false);
        expect(isTextField(element('<div contenteditable="false"><b id="t">x</b></div>', '#t'))).toBe(false);
        expect(isTextField(element('<p id="t">words</p>', '#t'))).toBe(false);
    });

    it('finds the link around an element that leads elsewhere, not to the same page, a download or a script', () => {
        const inside = element('<a href="admin?section=logs"><span id="t">Logs</span></a>', '#t');
        expect(linkAt(inside, 'a[href]')?.getAttribute('href')).toBe('admin?section=logs');
        expect(linkAt(element('<a id="t" href="#part-2">Part</a>', '#t'), 'a[href]')).toBeNull();
        expect(linkAt(element('<a id="t" href="files/a.txt" download>A</a>', '#t'), 'a[href]')).toBeNull();
        expect(linkAt(element('<a id="t" href="javascript:void 0">Run</a>', '#t'), 'a[href]')).toBeNull();
        expect(linkAt(element('<a id="t" href="">Here</a>', '#t'), 'a[href]')).toBeNull();
        expect(linkAt(element('<p id="t">words</p>', '#t'), 'a[href]')).toBeNull();
        expect(linkAt(null, 'a[href]')).toBeNull();
    });

    it("takes a menu event as a finger's by its pointer, else by a screen without a mouse", () => {
        expect(fromTouch(new PointerEvent('contextmenu', { pointerType: 'touch' }))).toBe(true);
        expect(fromTouch(new PointerEvent('contextmenu', { pointerType: 'mouse' }))).toBe(false);
        expect(fromTouch(new MouseEvent('contextmenu'))).toBe(false);

        setMediaQuery('(hover: none) and (pointer: coarse)', true);
        try {
            expect(fromTouch(new MouseEvent('contextmenu'))).toBe(true);
        } finally {
            setMediaQuery('(hover: none) and (pointer: coarse)', false);
        }
    });
});

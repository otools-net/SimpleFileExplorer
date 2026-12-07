import { DestroyRef, signal } from '@angular/core';
import { item } from '../../../testing/fakes';
import { LibraryItem } from '../../core/models/models';
import { ListingSelection } from '../listing-selection';
import { ListingStacks } from '../stacks/listing-stacks';
import { TouchRun } from './touch-run';

const ITEMS = ['a', 'b', 'c', 'd', 'e'].map((name) => item(`${name}.jpg`));

describe('TouchRun', () => {
    let host: HTMLElement;
    let picked: ListingSelection;
    let destroy: () => void;
    let under: Element | null;

    beforeEach(() => {
        host = document.body.appendChild(document.createElement('sfe-listing'));
        for (const file of ITEMS) host.appendChild(document.createElement('article')).dataset['path'] = file.path;
        const files = signal<LibraryItem[]>(ITEMS);
        picked = new ListingSelection({ items: files, stacks: new ListingStacks({ files, flat: () => true }) });
        under = null;
        Object.defineProperty(document, 'elementsFromPoint', {
            configurable: true,
            value: () => (under ? [under] : []),
        });
        let onDestroy = () => {};
        new TouchRun({ picked, selection: () => picked.paths(), items: files, host: () => host }).attach({
            onDestroy: (callback: () => void) => (onDestroy = callback),
        } as unknown as DestroyRef);
        destroy = () => onDestroy();
    });

    afterEach(() => {
        destroy();
        host.remove();
        delete (document as Partial<Document>).elementsFromPoint;
    });

    function touch(type: string, target: Element, touches: number): Event {
        const event = new Event(type, { bubbles: true, cancelable: true });
        const list = Array.from({ length: touches }, () => ({ identifier: 1, clientX: 5, clientY: 5 }));
        Object.defineProperty(event, 'touches', { value: list });
        target.dispatchEvent(event);
        return event;
    }

    /** A long press on `path` as the listing takes it: the item toggled, the menu event's default prevented. */
    function hold(path: string): void {
        const tile = host.querySelector(`[data-path="${path}"]`)!;
        touch('touchstart', tile, 1);
        const menu = new PointerEvent('contextmenu', { bubbles: true, cancelable: true, pointerType: 'touch' });
        tile.addEventListener('contextmenu', (event) => event.preventDefault(), { once: true });
        picked.select(
            ITEMS.find((one) => one.path === path)!,
            !picked.has(path),
            false,
        );
        tile.dispatchEvent(menu);
    }

    function slideTo(path: string): Event {
        under = host.querySelector(`[data-path="${path}"]`);
        return touch('touchmove', under!, 1);
    }

    it('selects the run from the item held to the one under the finger, and shrinks it back', () => {
        hold('b.jpg');
        expect(slideTo('d.jpg').defaultPrevented).toBe(true);
        expect([...picked.paths()]).toEqual(['b.jpg', 'c.jpg', 'd.jpg']);

        slideTo('c.jpg');
        expect([...picked.paths()]).toEqual(['b.jpg', 'c.jpg']);
        slideTo('a.jpg');
        expect([...picked.paths()].sort()).toEqual(['a.jpg', 'b.jpg']);
        touch('touchend', host, 0);

        under = host.querySelector('[data-path="e.jpg"]');
        expect(touch('touchmove', under!, 1).defaultPrevented).toBe(false);
        expect(picked.paths().has('e.jpg')).toBe(false);
    });

    it('deselects the run when the item held was deselected, keeping the rest', () => {
        picked.selectAll();
        hold('b.jpg');
        slideTo('d.jpg');

        expect([...picked.paths()]).toEqual(['a.jpg', 'e.jpg']);
    });

    it('drops the click a browser sends after the lift', () => {
        hold('a.jpg');
        slideTo('b.jpg');
        touch('touchend', host, 0);
        const click = new MouseEvent('click', { bubbles: true, cancelable: true });
        host.querySelector('[data-path="b.jpg"]')!.dispatchEvent(click);

        expect(click.defaultPrevented).toBe(true);
    });

    it('leaves a menu event the listing did not take, and a mouse one, to the page', () => {
        const tile = host.querySelector('[data-path="a.jpg"]')!;
        tile.dispatchEvent(new PointerEvent('contextmenu', { bubbles: true, cancelable: true, pointerType: 'touch' }));
        expect(slideTo('c.jpg').defaultPrevented).toBe(false);
        tile.addEventListener('contextmenu', (event) => event.preventDefault(), { once: true });
        tile.dispatchEvent(new PointerEvent('contextmenu', { bubbles: true, cancelable: true, pointerType: 'mouse' }));
        expect(slideTo('c.jpg').defaultPrevented).toBe(false);
        expect(picked.paths().size).toBe(0);
    });
});

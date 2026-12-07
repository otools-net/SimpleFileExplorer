import { DestroyRef, signal } from '@angular/core';
import { item } from '../../../testing/fakes';
import { LibraryItem } from '../../core/models/models';
import { ListingSelection } from '../listing-selection';
import { ListingStacks } from '../stacks/listing-stacks';
import { RubberBand } from './rubber-band';

/** Three tiles of 100 × 100 in a row, 20 px apart, from (0, 100). */
const ITEMS = [item('a.jpg'), item('b.jpg'), item('c.jpg')];

describe('RubberBand', () => {
    let host: HTMLElement;
    let picked: ListingSelection;
    let destroy: () => void;
    let frames: FrameRequestCallback[];

    beforeEach(() => {
        frames = [];
        vi.spyOn(window, 'requestAnimationFrame').mockImplementation((callback) => frames.push(callback));
        host = document.body.appendChild(document.createElement('sfe-listing'));
        ITEMS.forEach((file, i) => {
            const tile = host.appendChild(document.createElement('article'));
            tile.dataset['path'] = file.path;
            const left = i * 120;
            vi.spyOn(tile, 'getBoundingClientRect').mockReturnValue(
                DOMRect.fromRect({ x: left, y: 100, width: 100, height: 100 }),
            );
        });
        const files = signal<LibraryItem[]>(ITEMS);
        picked = new ListingSelection({
            items: files,
            stacks: new ListingStacks({ files, flat: () => true }),
        });
        let onDestroy = () => {};
        new RubberBand({
            picked,
            selection: () => picked.paths(),
            items: files,
            host: () => host,
        }).attach({ onDestroy: (callback: () => void) => (onDestroy = callback) } as unknown as DestroyRef);
        destroy = () => onDestroy();
    });

    afterEach(() => {
        destroy();
        host.remove();
        vi.restoreAllMocks();
    });

    function press(x: number, y: number, init: PointerEventInit = {}): void {
        host.dispatchEvent(
            new PointerEvent('pointerdown', { bubbles: true, pointerType: 'mouse', clientX: x, clientY: y, ...init }),
        );
        host.dispatchEvent(new MouseEvent('mousedown', { bubbles: true, cancelable: true, clientX: x, clientY: y }));
    }

    function drag(x: number, y: number): void {
        window.dispatchEvent(new MouseEvent('mousemove', { clientX: x, clientY: y, buttons: 1 }));
        frames.splice(0).forEach((frame) => frame(0));
    }

    it('selects the items a rectangle drawn on the empty space touches, in place of the selection', () => {
        picked.paint(new Set(), ['c.jpg'], true);
        press(10, 60);
        drag(12, 62);
        expect(document.querySelector('.rubber-band')).toBeNull();

        drag(130, 150);
        expect(document.querySelector('.rubber-band')).not.toBeNull();
        expect([...picked.paths()]).toEqual(['a.jpg', 'b.jpg']);

        drag(60, 150);
        expect([...picked.paths()]).toEqual(['a.jpg']);
        window.dispatchEvent(new MouseEvent('mouseup'));
        expect(document.querySelector('.rubber-band')).toBeNull();
    });

    it('adds to the selection with Ctrl or Shift, and puts it back on Esc', () => {
        picked.paint(new Set(), ['c.jpg'], true);
        press(10, 60, { shiftKey: true });
        drag(130, 150);
        expect([...picked.paths()].sort()).toEqual(['a.jpg', 'b.jpg', 'c.jpg']);

        document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, cancelable: true }));
        expect([...picked.paths()]).toEqual(['c.jpg']);
    });

    it('leaves a press on an item, and a touch, to their own gestures', () => {
        const tile = host.querySelector('article')!;
        tile.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true, pointerType: 'mouse' }));
        drag(300, 300);
        press(10, 60, { pointerType: 'touch' });
        drag(300, 300);

        expect(picked.paths().size).toBe(0);
        expect(document.querySelector('.rubber-band')).toBeNull();
    });
});

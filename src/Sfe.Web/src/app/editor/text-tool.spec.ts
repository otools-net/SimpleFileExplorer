import { ComponentFixture, TestBed } from '@angular/core/testing';
import { fakeCanvases, item, loadConfig, mockApi, settle, testProviders } from '../../testing/fakes';
import { DrawTool } from './draw-tool';
import { describeEdit, PICTURE_LOADER, renderEdits, TextOperation } from './edits';
import { ImageEditorDialog } from './image-editor.dialog';
import { isLight } from './text-edits';

/** A decoded picture of the given size (jsdom decodes nothing). */
function picture(width: number, height: number): HTMLImageElement {
    const image = document.createElement('img');
    Object.defineProperty(image, 'naturalWidth', { value: width });
    Object.defineProperty(image, 'naturalHeight', { value: height });
    return image;
}

/** A pointer event at a point of the screen (jsdom has no PointerEvent). */
function pointer(type: string, clientX: number, clientY: number): Event {
    const event = new MouseEvent(type, { bubbles: true, cancelable: true, clientX, clientY, button: 0 });
    Object.defineProperty(event, 'pointerId', { value: 1 });
    return event;
}

const text = (lines: string[], background = true, colour = '#e53935'): TextOperation => ({
    kind: 'text',
    position: [100, 50],
    lines,
    size: 40,
    colour,
    background,
});

afterEach(() => {
    vi.restoreAllMocks();
    localStorage.clear();
});

describe('text edits', () => {
    function callsOf(operation: TextOperation): unknown[][] {
        const { calls } = fakeCanvases();
        renderEdits(document.createElement('img'), { width: 800, height: 600 }, [operation]);
        return calls.map((call) => call.slice(1));
    }

    it('writes each line under the one before, in the colour, on a box of the opposite tone', () => {
        const calls = callsOf(text(['Hello', 'world!']));

        expect(calls).toEqual(
            expect.arrayContaining([
                ['=fillStyle', 'rgb(255 255 255 / 0.85)'],
                // The widest line is 60 px (10 per letter in the fake); two lines of 40 px, 50 px apart; a margin of 12.
                ['fillRect', 88, 38, 84, 114],
                ['fillText', 'Hello', 100, 50],
                ['fillText', 'world!', 100, 100],
            ]),
        );
        expect(calls.filter((call) => call[0] === '=font')[0][1]).toContain('40px');
    });

    it('has a dark box behind light text, and none when asked', () => {
        expect(callsOf(text(['Hi'], true, '#fdd835'))).toEqual(
            expect.arrayContaining([['=fillStyle', 'rgb(0 0 0 / 0.72)']]),
        );
        expect(callsOf(text(['Hi'], false)).some((call) => call[0] === 'fillRect')).toBe(false);
        expect([isLight('#ffffff'), isLight('#fdd835'), isLight('#1e88e5'), isLight('#000000')]).toEqual([
            true,
            true,
            false,
            false,
        ]);
    });

    it('names the text it writes, cut when long', () => {
        expect(describeEdit(text(['Look', 'here']))).toBe('Text “Look here”');
        expect(describeEdit(text(['A very long caption under the picture']))).toBe('Text “A very long caption und…”');
    });

    it('sizes the letters from the picture and remembers the size and the background', () => {
        const tool = new DrawTool();
        expect(tool.letters({ width: 4000, height: 3000 })).toBe(160);
        tool.setTextSize(0);
        tool.setBackground(false);

        const again = new DrawTool();
        expect(again.letters({ width: 4000, height: 3000 })).toBe(100);
        expect(again.textOperation([1, 2], ['x'], { width: 4000, height: 3000 }).background).toBe(false);
    });
});

describe('ImageEditorDialog › Text', () => {
    let fixture: ComponentFixture<ImageEditorDialog>;
    let element: HTMLElement;

    const layer = () => element.querySelector<HTMLElement>('.text-layer')!;
    const box = () => element.querySelector<HTMLTextAreaElement>('.text-draft');
    const operations = () => fixture.componentInstance['history'].operations();

    async function openText(): Promise<void> {
        const api = mockApi();
        TestBed.configureTestingModule({
            providers: testProviders(api, {
                provide: PICTURE_LOADER,
                useValue: () => Promise.resolve(picture(4000, 3000)),
            }),
        });
        await loadConfig(api);
        fakeCanvases();
        fixture = TestBed.createComponent(ImageEditorDialog);
        element = fixture.nativeElement;
        await fixture.whenStable();
        await fixture.componentInstance.open(item('Media/photo.jpg', { kind: 'image' }));
        await settle();
        element.querySelector<HTMLButtonElement>('[data-tool="text"]')!.click();
        await settle();
        // Shown 400 × 300 on the screen: a tenth of the picture.
        vi.spyOn(layer(), 'getBoundingClientRect').mockReturnValue({
            left: 0,
            top: 0,
            width: 400,
            height: 300,
        } as DOMRect);
    }

    async function write(value: string): Promise<void> {
        box()!.value = value;
        box()!.dispatchEvent(new Event('input'));
        await settle();
    }

    function key(init: KeyboardEventInit, target: Element = box()!): KeyboardEvent {
        const event = new KeyboardEvent('keydown', { bubbles: true, cancelable: true, ...init });
        target.dispatchEvent(event);
        return event;
    }

    afterEach(() => TestBed.resetTestingModule());

    it('opens a box where the picture is clicked, at its scale, and places the text with Ctrl+Enter', async () => {
        await openText();
        layer().dispatchEvent(pointer('pointerdown', 40, 30));
        await settle();

        expect(document.activeElement).toBe(box());
        expect(box()!.style.left).toBe('10%');
        expect(box()!.style.top).toBe('10%');
        await write('Look\nhere');
        expect(box()!.rows).toBe(2);
        // T, C and the other keys are letters in the box, not the editor's.
        key({ key: 'c' });
        expect(element.querySelector('[data-tool="text"]')!.getAttribute('aria-pressed')).toBe('true');

        key({ key: 'Enter', ctrlKey: true });
        await settle();

        expect(box()).toBeNull();
        expect(operations()[0]).toMatchObject({
            kind: 'text',
            position: [400, 300],
            lines: ['Look', 'here'],
            size: 160,
        });
    });

    it('drops the text with Esc, without closing the editor, and places nothing empty', async () => {
        await openText();
        layer().dispatchEvent(pointer('pointerdown', 40, 30));
        await settle();
        await write('Gone');

        const escape = key({ key: 'Escape' });
        await settle();
        expect(escape.defaultPrevented).toBe(true);
        expect(box()).toBeNull();
        expect(element.querySelector<HTMLDialogElement>('dialog')!.open).toBe(true);

        layer().dispatchEvent(pointer('pointerdown', 40, 30));
        await settle();
        await write('   ');
        box()!.dispatchEvent(new Event('blur'));
        await settle();
        expect(operations()).toEqual([]);
    });

    it('places the text being written when the picture is clicked elsewhere, or saved', async () => {
        await openText();
        layer().dispatchEvent(pointer('pointerdown', 40, 30));
        await settle();
        await write('First');
        layer().dispatchEvent(pointer('pointerdown', 200, 150));
        await settle();
        expect(operations()).toHaveLength(1);
        await write('Second');

        key({ key: 's', ctrlKey: true });
        await settle();

        expect(operations().map((operation) => (operation as TextOperation).lines)).toEqual([['First'], ['Second']]);
    });
});

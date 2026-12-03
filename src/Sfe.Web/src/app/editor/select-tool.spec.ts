import { ComponentFixture, TestBed } from '@angular/core/testing';
import { fakeCanvases, item, loadConfig, mockApi, settle, testProviders } from '../../testing/fakes';
import { EditHistory } from './edit-history';
import { EditOperation, PICTURE_LOADER, ShapeOperation, TextOperation } from './edits';
import { ImageEditorDialog } from './image-editor.dialog';
import { boundsOf, firstMovable, handlesOf, hitTest, moved, withHandle } from './selection';
import { Point } from './shape-edits';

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

const shape = (kind: ShapeOperation['shape'], points: Point[], fill = false): ShapeOperation => ({
    kind: 'shape',
    shape: kind,
    points,
    colour: '#e53935',
    width: 10,
    fill,
});
const text: TextOperation = {
    kind: 'text',
    position: [100, 100],
    lines: ['Hi there'],
    size: 40,
    colour: '#000000',
    background: false,
};
/** 10 pixels per letter, as the fake canvas measures. */
const measure = (operation: TextOperation) => Math.max(...operation.lines.map((line) => line.length * 10));

afterEach(() => {
    vi.restoreAllMocks();
    localStorage.clear();
});

describe('selection', () => {
    const line = shape('line', [
        [0, 0],
        [100, 0],
    ]);
    const box = shape('rect', [
        [200, 200],
        [300, 300],
    ]);
    const filled = shape(
        'ellipse',
        [
            [400, 0],
            [500, 100],
        ],
        true,
    );

    it('can select only what was drawn after the last crop or turn', () => {
        const crop: EditOperation = { kind: 'crop', rect: { x: 0, y: 0, width: 10, height: 10 } };
        expect(firstMovable([line, crop, box, text])).toBe(2);
        expect(firstMovable([line, box])).toBe(0);
        expect(firstMovable([line, { kind: 'rotate', turns: 1 }])).toBe(2);
    });

    it('hits a line near it, an empty box on its outline, a filled one inside, the topmost first', () => {
        const all = [line, box, filled, text];
        expect(hitTest(all, 0, [50, 8], 4, measure)).toBe(0);
        expect(hitTest(all, 0, [50, 30], 4, measure)).toBeNull();
        expect(hitTest(all, 0, [250, 203], 4, measure)).toBe(1);
        expect(hitTest(all, 0, [250, 250], 4, measure)).toBeNull();
        expect(hitTest(all, 0, [450, 50], 4, measure)).toBe(2);
        expect(hitTest(all, 0, [150, 110], 4, measure)).toBe(3);
        // Not before `from`.
        expect(hitTest(all, 1, [50, 8], 4, measure)).toBeNull();
        expect(hitTest([box, { ...box }], 0, [250, 203], 4, measure)).toBe(1);
    });

    it('moves an edit and drags a line by its ends', () => {
        expect(moved(line, 5, -3)).toMatchObject({
            points: [
                [5, -3],
                [105, -3],
            ],
        });
        expect(moved(text, 10, 20)).toMatchObject({ position: [110, 120] });
        expect(handlesOf(line)).toEqual([
            [0, 0],
            [100, 0],
        ]);
        expect(handlesOf(text)).toEqual([]);
        expect(withHandle(line, 1, [50, 50]).points).toEqual([
            [0, 0],
            [50, 50],
        ]);
        expect(boundsOf(line)).toEqual({ x: -5, y: -5, width: 110, height: 10 });
        expect(boundsOf(text, measure)).toEqual({ x: 100, y: 100, width: 80, height: 40 });
    });
});

describe('EditHistory', () => {
    it('undoes and redoes a change of an edit as one step, named', () => {
        const history = new EditHistory();
        const arrow = shape('arrow', [
            [0, 0],
            [10, 10],
        ]);
        history.add(arrow);
        history.replace(0, moved(arrow, 5, 5) as ShapeOperation, 'Arrow moved');
        history.replace(0, null, 'Arrow deleted');

        expect(history.operations()).toEqual([]);
        expect(history.undoHint()).toBe('Undo: Arrow deleted (Ctrl+Z).');
        history.undo();
        expect(history.operations()[0]).toMatchObject({
            points: [
                [5, 5],
                [15, 15],
            ],
        });
        history.undo();
        expect(history.operations()).toEqual([arrow]);
        expect(history.redoHint()).toBe('Redo: Arrow moved (Ctrl+Y).');
        history.redo();
        expect(history.operations()[0]).toMatchObject({
            points: [
                [5, 5],
                [15, 15],
            ],
        });
    });
});

describe('ImageEditorDialog › Select', () => {
    let fixture: ComponentFixture<ImageEditorDialog>;
    let element: HTMLElement;

    const undo = () => element.querySelector<HTMLButtonElement>('button[aria-label="Undo"]')!;
    const operations = () => fixture.componentInstance['history'].operations();
    const tool = async (id: string) => {
        element.querySelector<HTMLButtonElement>(`[data-tool="${id}"]`)!.click();
        await settle();
    };
    /** The picture shows 400 × 300 on the screen: a tenth of its size. */
    const layerAt = (selector: string) => {
        const layer = element.querySelector<HTMLElement>(selector)!;
        vi.spyOn(layer, 'getBoundingClientRect').mockReturnValue({
            left: 0,
            top: 0,
            width: 400,
            height: 300,
        } as DOMRect);
        return layer;
    };
    const drag = async (layer: HTMLElement, from: [number, number], to: [number, number]) => {
        layer.dispatchEvent(pointer('pointerdown', ...from));
        layer.dispatchEvent(pointer('pointermove', (from[0] + to[0]) / 2, (from[1] + to[1]) / 2));
        layer.dispatchEvent(pointer('pointerup', ...to));
        await settle();
    };

    beforeEach(async () => {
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
        // An arrow across the middle, from (100, 150) to (300, 150) on the screen.
        await tool('arrow');
        await drag(layerAt('.draw-layer'), [100, 150], [300, 150]);
        await tool('select');
    });

    afterEach(() => TestBed.resetTestingModule());

    it('selects the arrow by a click on it, and moves it by a drag, as one step to undo', async () => {
        const layer = layerAt('.select-layer');
        layer.dispatchEvent(pointer('pointerdown', 200, 151));
        layer.dispatchEvent(pointer('pointerup', 200, 151));
        await settle();
        // Around the arrow: from (1000, 1500) to (3000, 1500), 16 px wide, on a 4000 × 3000 picture.
        const selectBox = element.querySelector<HTMLElement>('.selection-box')!.style;
        expect([selectBox.left, selectBox.top, selectBox.width, selectBox.height].join(' ')).toMatch(
            /^24\.8% 49\.73\d*% 50\.4% 0\.53\d*%$/,
        );
        expect(element.querySelectorAll('.selection-handle')).toHaveLength(2);

        await drag(layer, [200, 151], [220, 181]);

        expect(operations()).toHaveLength(1);
        expect((operations()[0] as ShapeOperation).points).toEqual([
            [1200, 1800],
            [3200, 1800],
        ]);
        expect(undo().title).toBe('Undo: Arrow moved (Ctrl+Z).');
        undo().click();
        await settle();
        expect((operations()[0] as ShapeOperation).points[0]).toEqual([1000, 1500]);
    });

    it('reshapes it by a handle, restyles it from the options bar, and deletes it with Delete', async () => {
        const layer = layerAt('.select-layer');
        // Selected first: its handles show; then the end handle, at (300, 150) on the screen.
        await drag(layer, [200, 151], [200, 151]);
        await drag(layer, [300, 150], [300, 50]);
        expect((operations()[0] as ShapeOperation).points[0]).toEqual([1000, 1500]);
        expect((operations()[0] as ShapeOperation).points[1]).toEqual([3000, 500]);
        expect(undo().title).toBe('Undo: Arrow changed (Ctrl+Z).');

        element.querySelector<HTMLButtonElement>('.draw-swatch[aria-label="Blue"]')!.click();
        await settle();
        expect((operations()[0] as ShapeOperation).colour).toBe('#1e88e5');

        element
            .querySelector('dialog')!
            .dispatchEvent(new KeyboardEvent('keydown', { key: 'Delete', bubbles: true, cancelable: true }));
        await settle();
        expect(operations()).toEqual([]);
        expect(undo().title).toBe('Undo: Arrow deleted (Ctrl+Z).');
        expect(element.querySelector('.editor-options-hint')).not.toBeNull();
    });

    it('clears the selection on a click where nothing is', async () => {
        const layer = layerAt('.select-layer');
        await drag(layer, [200, 151], [200, 151]);
        expect(element.querySelector('.selection-box')).not.toBeNull();

        await drag(layer, [50, 50], [50, 50]);

        expect(element.querySelector('.selection-box')).toBeNull();
        expect(operations()).toHaveLength(1);
    });

    it('changes a text on a double click, in the text tool, as one step', async () => {
        await tool('text');
        layerAt('.text-layer').dispatchEvent(pointer('pointerdown', 40, 40));
        await settle();
        const box = () => element.querySelector<HTMLTextAreaElement>('.text-draft')!;
        box().value = 'Old';
        box().dispatchEvent(new Event('input'));
        box().dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', ctrlKey: true, bubbles: true }));
        await settle();
        await tool('select');

        layerAt('.select-layer').dispatchEvent(new MouseEvent('dblclick', { bubbles: true, clientX: 45, clientY: 45 }));
        await settle();
        await settle();
        expect(box().value).toBe('Old');
        box().value = 'New';
        box().dispatchEvent(new Event('input'));
        box().dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', ctrlKey: true, bubbles: true }));
        await settle();

        expect(operations()).toHaveLength(2);
        expect((operations()[1] as TextOperation).lines).toEqual(['New']);
        expect(undo().title).toBe('Undo: Text “Old” changed (Ctrl+Z).');
    });
});

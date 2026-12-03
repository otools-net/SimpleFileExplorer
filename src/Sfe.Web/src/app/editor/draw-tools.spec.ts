import { ComponentFixture, TestBed } from '@angular/core/testing';
import { fakeCanvases, item, loadConfig, mockApi, settle, testProviders } from '../../testing/fakes';
import { DrawTool, SIZES } from './draw-tool';
import { EditOperation, editedSize, PICTURE_LOADER, renderEdits, ShapeOperation } from './edits';
import { ImageEditorDialog } from './image-editor.dialog';
import { constrain, Point } from './shape-edits';

/** A decoded picture of the given size (jsdom decodes nothing). */
function picture(width: number, height: number): HTMLImageElement {
    const image = document.createElement('img');
    Object.defineProperty(image, 'naturalWidth', { value: width });
    Object.defineProperty(image, 'naturalHeight', { value: height });
    return image;
}

/** A pointer event at a point of the screen (jsdom has no PointerEvent). */
function pointer(type: string, clientX: number, clientY: number, init: MouseEventInit = {}): Event {
    const event = new MouseEvent(type, { bubbles: true, cancelable: true, clientX, clientY, button: 0, ...init });
    Object.defineProperty(event, 'pointerId', { value: 1 });
    return event;
}

const shape = (kind: ShapeOperation['shape'], points: Point[], fill = false): ShapeOperation => ({
    kind: 'shape',
    shape: kind,
    points,
    colour: '#e53935',
    width: 8,
    fill,
});

afterEach(() => {
    vi.restoreAllMocks();
    localStorage.clear();
});

describe('shape edits', () => {
    /** The calls a shape makes on its canvas, without the canvas, after the picture is copied. */
    function callsOf(operation: EditOperation): unknown[][] {
        const { calls } = fakeCanvases();
        renderEdits(document.createElement('img'), { width: 400, height: 300 }, [operation]);
        return calls.map((call) => call.slice(1));
    }
    const names = (calls: unknown[][]) => calls.map((call) => call[0]);

    it('keeps the picture its size, and draws each shape over it in its colour', () => {
        expect(
            editedSize({ width: 400, height: 300 }, [
                shape('line', [
                    [0, 0],
                    [10, 10],
                ]),
            ]),
        ).toEqual({
            width: 400,
            height: 300,
        });
        const line = callsOf(
            shape('line', [
                [10, 20],
                [110, 20],
            ]),
        );
        expect(line).toEqual(
            expect.arrayContaining([
                ['=strokeStyle', '#e53935'],
                ['=lineWidth', 8],
            ]),
        );
        expect(line).toEqual(expect.arrayContaining([['moveTo', 10, 20], ['lineTo', 110, 20], ['stroke']]));
    });

    it('outlines a box or an ellipse, or fills it', () => {
        expect(
            callsOf(
                shape('rect', [
                    [50, 40],
                    [10, 20],
                ]),
            ),
        ).toEqual(expect.arrayContaining([['rect', 10, 20, 40, 20], ['stroke']]));
        const filled = names(
            callsOf(
                shape(
                    'rect',
                    [
                        [10, 20],
                        [50, 40],
                    ],
                    true,
                ),
            ),
        );
        expect(filled).toContain('fill');
        expect(filled).not.toContain('stroke');
        expect(
            callsOf(
                shape('ellipse', [
                    [0, 0],
                    [100, 50],
                ]),
            ),
        ).toEqual(expect.arrayContaining([['ellipse', 50, 25, 50, 25, 0, 0, Math.PI * 2]]));
    });

    it('draws an arrow as a shaft and a filled head at its end', () => {
        const calls = callsOf(
            shape('arrow', [
                [0, 0],
                [200, 0],
            ]),
        );

        // The head is 4 times the width (32), and the shaft stops inside it.
        expect(calls).toEqual(
            expect.arrayContaining([
                ['lineTo', 200 - 32 * 0.6, 0],
                ['moveTo', 200, 0],
            ]),
        );
        expect(names(calls).filter((name) => name === 'fill')).toHaveLength(1);
    });

    it('draws a pen stroke as a smoothed outline, filled', () => {
        const calls = callsOf(
            shape('pen', [
                [10, 10],
                [20, 15],
                [30, 12],
                [40, 30],
            ]),
        );

        expect(names(calls).filter((name) => name === 'lineTo').length).toBeGreaterThan(4);
        expect(names(calls)).toContain('fill');
    });

    it('keeps a line at 45° steps and a box square with Shift', () => {
        expect(constrain('line', [0, 0], [100, 8])).toEqual([100, 0]);
        expect(constrain('arrow', [0, 0], [90, 100])).toEqual([95, 95]);
        expect(constrain('rect', [10, 10], [60, 30])).toEqual([60, 60]);
        expect(constrain('ellipse', [10, 10], [-40, 30])).toEqual([-40, 60]);
    });
});

describe('DrawTool', () => {
    it('sizes lines from the picture, so they look the same on a small and a large one', () => {
        const tool = new DrawTool();

        expect(tool.width({ width: 4000, height: 3000 })).toBe(16);
        expect(tool.width({ width: 1000, height: 800 })).toBe(4);
        expect(tool.width({ width: 100, height: 80 })).toBe(2);
        tool.setSize(SIZES.length - 1);
        expect(tool.width({ width: 4000, height: 3000 })).toBe(64);
    });

    it('remembers the colour, the width and the fill in this browser, refusing what is not one', () => {
        const tool = new DrawTool();
        tool.setColour('#1E88E5');
        tool.setSize(3);
        tool.setFill(true);
        tool.setColour('red; background: url(x)');
        tool.setSize(9);

        const again = new DrawTool();
        expect([again.colour(), again.size(), again.fill()]).toEqual(['#1e88e5', 3, true]);
        // Only boxes are filled.
        expect(again.operation('line', [], { width: 10, height: 10 }).fill).toBe(false);
        expect(again.operation('rect', [], { width: 10, height: 10 }).fill).toBe(true);
    });
});

describe('ImageEditorDialog › Drawing', () => {
    let fixture: ComponentFixture<ImageEditorDialog>;
    let element: HTMLElement;

    const undo = () => element.querySelector<HTMLButtonElement>('button[aria-label="Undo"]')!;
    const layer = () => element.querySelector<HTMLCanvasElement>('.draw-layer')!;

    async function openWith(tool: string): Promise<void> {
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
        element.querySelector<HTMLButtonElement>(`[data-tool="${tool}"]`)!.click();
        await settle();
        // The picture is shown 400 × 300 on the screen: a tenth of its size.
        vi.spyOn(layer(), 'getBoundingClientRect').mockReturnValue({
            left: 0,
            top: 0,
            width: 400,
            height: 300,
        } as DOMRect);
    }

    afterEach(() => TestBed.resetTestingModule());

    it('draws an arrow by a drag, in pixels of the picture, as one edit to undo', async () => {
        await openWith('arrow');

        layer().dispatchEvent(pointer('pointerdown', 40, 30));
        layer().dispatchEvent(pointer('pointermove', 100, 60));
        layer().dispatchEvent(pointer('pointerup', 200, 30));
        await settle();

        expect(undo().title).toBe('Undo: Arrow (Ctrl+Z).');
        const operation = fixture.componentInstance['history'].operations()[0] as ShapeOperation;
        expect(operation).toMatchObject({
            shape: 'arrow',
            points: [
                [400, 300],
                [2000, 300],
            ],
            colour: '#e53935',
            width: 16,
        });
    });

    it('keeps a pen stroke through every point, and draws nothing for a click with a line', async () => {
        await openWith('pen');
        layer().dispatchEvent(pointer('pointerdown', 10, 10));
        for (const x of [20, 30, 40]) layer().dispatchEvent(pointer('pointermove', x, 10 + x / 10));
        layer().dispatchEvent(pointer('pointerup', 50, 20));
        await settle();
        const pen = fixture.componentInstance['history'].operations()[0] as ShapeOperation;
        expect(pen.points.length).toBeGreaterThanOrEqual(5);

        element.querySelector<HTMLButtonElement>('[data-tool="line"]')!.click();
        await settle();
        vi.spyOn(layer(), 'getBoundingClientRect').mockReturnValue({
            left: 0,
            top: 0,
            width: 400,
            height: 300,
        } as DOMRect);
        layer().dispatchEvent(pointer('pointerdown', 50, 50));
        layer().dispatchEvent(pointer('pointerup', 50, 50));
        await settle();
        expect(fixture.componentInstance['history'].operations()).toHaveLength(1);
    });

    it('draws a square with Shift, filled when Fill is on, with the colour picked', async () => {
        await openWith('rect');
        element.querySelector<HTMLButtonElement>('.draw-swatch[aria-label="Blue"]')!.click();
        const fill = element.querySelector<HTMLInputElement>('.draw-fill input')!;
        fill.checked = true;
        fill.dispatchEvent(new Event('change'));
        await settle();

        layer().dispatchEvent(pointer('pointerdown', 10, 10));
        layer().dispatchEvent(pointer('pointerup', 60, 30, { shiftKey: true }));
        await settle();

        expect(fixture.componentInstance['history'].operations()[0]).toMatchObject({
            shape: 'rect',
            points: [
                [100, 100],
                [600, 600],
            ],
            colour: '#1e88e5',
            fill: true,
        });
    });
});

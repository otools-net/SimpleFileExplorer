import { ChangeDetectionStrategy, Component, ElementRef, input, output, viewChild } from '@angular/core';
import { DrawTool } from './draw-tool';
import { ShapeOperation, Size } from './edits';
import { constrain, drawShape, Point } from './shape-edits';

/** A drag in progress: the pointer that draws, and the points so far, in the picture's pixels. */
interface Stroke {
    pointerId: number;
    points: Point[];
}

/**
 * The layer over the picture where the drawing tools draw: a drag with the mouse, a pen or a finger makes the shape
 * (`DrawTool`), shown live on a canvas of the layer's size on the screen (not the picture's, which may be huge), then
 * given to the editor as an edit (`drawn`) when the pointer is lifted. Positions are measured on the layer's box,
 * so it works at any zoom. Shift keeps lines at 45° steps and boxes square.
 */
@Component({
    selector: 'sfe-draw-layer',
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { style: 'display: contents' },
    template: `<canvas
        #canvas
        class="draw-layer"
        (pointerdown)="start($event)"
        (pointermove)="move($event)"
        (pointerup)="end($event)"
        (pointercancel)="cancel()"
    ></canvas>`,
})
export class DrawLayerComponent {
    readonly tool = input.required<DrawTool>();
    readonly shape = input.required<ShapeOperation['shape']>();
    /** The size of the picture, in pixels. */
    readonly size = input.required<Size>();
    readonly drawn = output<ShapeOperation>();

    private readonly canvasRef = viewChild.required<ElementRef<HTMLCanvasElement>>('canvas');
    private stroke: Stroke | null = null;

    protected start(event: PointerEvent): void {
        if (event.button !== 0 || this.stroke) return;
        event.preventDefault();
        const canvas = this.canvasRef().nativeElement;
        canvas.setPointerCapture?.(event.pointerId);
        // The preview's resolution: the layer's size on the screen, measured now (the zoom may have changed).
        const box = canvas.getBoundingClientRect();
        canvas.width = Math.max(1, Math.round(box.width * devicePixelRatio));
        canvas.height = Math.max(1, Math.round(box.height * devicePixelRatio));
        const point = this.pointAt(event);
        this.stroke = { pointerId: event.pointerId, points: [point, point] };
        this.preview();
    }

    protected move(event: PointerEvent): void {
        const stroke = this.stroke;
        if (!stroke || event.pointerId !== stroke.pointerId) return;
        const point = this.pointAt(event);
        if (this.shape() === 'pen') stroke.points.push(point);
        else {
            const start = stroke.points[0];
            stroke.points = [start, event.shiftKey ? constrain(this.shape(), start, point) : point];
        }
        this.preview();
    }

    protected end(event: PointerEvent): void {
        const stroke = this.stroke;
        if (!stroke || event.pointerId !== stroke.pointerId) return;
        this.move(event);
        this.cancel();
        const [start, last] = [stroke.points[0], stroke.points[stroke.points.length - 1]];
        // A click without a drag draws nothing (a pen's dot is drawn: it has a point).
        if (this.shape() !== 'pen' && start[0] === last[0] && start[1] === last[1]) return;
        this.drawn.emit(this.tool().operation(this.shape(), stroke.points, this.size()));
    }

    /** The drag ends without an edit; the preview is cleared. */
    protected cancel(): void {
        this.stroke = null;
        const canvas = this.canvasRef().nativeElement;
        canvas.getContext('2d')?.clearRect(0, 0, canvas.width, canvas.height);
    }

    /** The point of the picture under the pointer, in its pixels, kept within the picture. */
    private pointAt(event: PointerEvent): Point {
        const box = this.canvasRef().nativeElement.getBoundingClientRect();
        const { width, height } = this.size();
        const x = box.width ? ((event.clientX - box.left) / box.width) * width : 0;
        const y = box.height ? ((event.clientY - box.top) / box.height) * height : 0;
        return [Math.round(Math.min(width, Math.max(0, x))), Math.round(Math.min(height, Math.max(0, y)))];
    }

    /** The shape so far, on the layer's canvas, scaled from the picture's pixels to the canvas's. */
    private preview(): void {
        const stroke = this.stroke;
        const canvas = this.canvasRef().nativeElement;
        const context = canvas.getContext('2d');
        if (!stroke || !context) return;
        const { width, height } = this.size();
        context.setTransform(1, 0, 0, 1, 0, 0);
        context.clearRect(0, 0, canvas.width, canvas.height);
        context.setTransform(canvas.width / width, 0, 0, canvas.height / height, 0, 0);
        drawShape(context, this.tool().operation(this.shape(), stroke.points, this.size()));
    }
}

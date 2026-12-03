import {
    ChangeDetectionStrategy,
    Component,
    computed,
    ElementRef,
    input,
    model,
    output,
    signal,
    viewChild,
} from '@angular/core';
import { EditOperation, Size } from './edits';
import { Drawn, boundsOf, handlesOf, hitTest, isDrawn, moved, withHandle } from './selection';
import { drawShape, Point } from './shape-edits';
import { drawText } from './text-edits';

/** The screen pixels around a line that still pick it: more for a finger. */
const REACH = { mouse: 6, touch: 16 };
/** A press that moves less than this (screen pixels) is a click: it selects, it doesn't move. */
const SLOP = 3;

/** A press on the selected edit or one of its handles, then the drag. */
interface Grab {
    pointerId: number;
    index: number;
    /** -1: the whole edit moves; 0 or 1: that end (a line's) or corner (a box's). */
    handle: -1 | 0 | 1;
    start: Point;
    startScreen: [number, number];
    original: Drawn;
    /** The edit as it is dragged; null until the pointer moved past the slop. */
    current: Drawn | null;
}

/**
 * The select tool's layer over the picture: a press picks the topmost edit drawn since the last crop or turn
 * (`selected`), a drag moves it, or reshapes it by its handles (a line's ends, a box's corners). While it is dragged,
 * the editor shows the picture without it (`grabbed`) and this layer draws it where it goes; on the lift it becomes
 * a change of the edit (`dropped`). A double click on a text asks to edit it (`editText`).
 */
@Component({
    selector: 'sfe-select-layer',
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { style: 'display: contents' },
    templateUrl: './select-layer.component.html',
})
export class SelectLayerComponent {
    readonly operations = input.required<readonly EditOperation[]>();
    /** The first edit that can be selected. */
    readonly from = input.required<number>();
    /** The size of the picture, in pixels. */
    readonly size = input.required<Size>();
    readonly selected = model<number | null>(null);
    /** A drag started on the edit at this index: the picture is shown without it. */
    readonly grabbed = output<number>();
    /** The drag ended: the edit at `index` becomes `operation` (null: it went back where it was). */
    readonly dropped = output<{ index: number; operation: Drawn | null; change: 'moved' | 'changed' }>();
    readonly editText = output<number>();

    private readonly canvasRef = viewChild.required<ElementRef<HTMLCanvasElement>>('canvas');
    private grab: Grab | null = null;
    /** The edit shown selected: as dragged, else as it is. */
    private readonly dragged = signal<Drawn | null>(null);
    protected readonly shown = computed((): Drawn | null => {
        const index = this.selected();
        const operation = index === null ? undefined : this.operations()[index];
        return this.dragged() ?? (isDrawn(operation) ? operation : null);
    });
    protected readonly box = computed(() => {
        const shown = this.shown();
        return shown ? boundsOf(shown) : null;
    });
    protected readonly handles = computed(() => {
        const shown = this.shown();
        return shown ? handlesOf(shown) : [];
    });

    protected percent(value: number, total: number): number {
        return total ? (value / total) * 100 : 0;
    }

    protected press(event: PointerEvent): void {
        if (event.button !== 0 || this.grab) return;
        event.preventDefault();
        const point = this.pointAt(event);
        const reach = this.reach(event);
        const selected = this.selected();
        const current = selected === null ? undefined : this.operations()[selected];
        const handle = isDrawn(current) ? handlesOf(current).findIndex((each) => near(each, point, reach * 1.5)) : -1;
        const index = handle >= 0 ? selected : hitTest(this.operations(), this.from(), point, reach);
        this.selected.set(index);
        const operation = index === null ? undefined : this.operations()[index];
        if (index === null || !isDrawn(operation)) return;
        this.canvasRef().nativeElement.setPointerCapture?.(event.pointerId);
        this.grab = {
            pointerId: event.pointerId,
            index,
            handle: handle as -1 | 0 | 1,
            start: point,
            startScreen: [event.clientX, event.clientY],
            original: operation,
            current: null,
        };
    }

    protected drag(event: PointerEvent): void {
        const grab = this.grab;
        if (!grab || event.pointerId !== grab.pointerId) return;
        const [sx, sy] = grab.startScreen;
        if (!grab.current && Math.hypot(event.clientX - sx, event.clientY - sy) < SLOP) return;
        if (!grab.current) {
            this.prepareCanvas();
            this.grabbed.emit(grab.index);
        }
        const point = this.pointAt(event);
        const original = grab.original;
        grab.current =
            grab.handle >= 0 && original.kind === 'shape'
                ? withHandle(original, grab.handle as 0 | 1, point)
                : moved(original, point[0] - grab.start[0], point[1] - grab.start[1]);
        this.dragged.set(grab.current);
        this.preview(grab.current);
    }

    protected lift(event: PointerEvent): void {
        const grab = this.grab;
        if (!grab || event.pointerId !== grab.pointerId) return;
        this.drag(event);
        this.end();
        if (grab.current)
            this.dropped.emit({
                index: grab.index,
                operation: grab.current,
                change: grab.handle >= 0 ? 'changed' : 'moved',
            });
    }

    /** The drag is called off: the edit stays where it was. */
    protected cancel(): void {
        const grab = this.grab;
        this.end();
        if (grab?.current) this.dropped.emit({ index: grab.index, operation: null, change: 'moved' });
    }

    protected doubleClick(event: MouseEvent): void {
        const index = hitTest(this.operations(), this.from(), this.pointAt(event), this.reach(event));
        if (index !== null && this.operations()[index]?.kind === 'text') this.editText.emit(index);
    }

    private end(): void {
        this.grab = null;
        this.dragged.set(null);
        const canvas = this.canvasRef().nativeElement;
        canvas.getContext('2d')?.clearRect(0, 0, canvas.width, canvas.height);
    }

    /** Pixels of the picture that a few pixels of the screen make, at the zoom shown. */
    private reach(event: MouseEvent): number {
        const box = this.canvasRef().nativeElement.getBoundingClientRect();
        const screen = (event as PointerEvent).pointerType === 'touch' ? REACH.touch : REACH.mouse;
        return box.width ? (screen * this.size().width) / box.width : screen;
    }

    private pointAt(event: MouseEvent): Point {
        const box = this.canvasRef().nativeElement.getBoundingClientRect();
        const { width, height } = this.size();
        const x = box.width ? ((event.clientX - box.left) / box.width) * width : 0;
        const y = box.height ? ((event.clientY - box.top) / box.height) * height : 0;
        return [Math.round(x), Math.round(y)];
    }

    private prepareCanvas(): void {
        const canvas = this.canvasRef().nativeElement;
        const box = canvas.getBoundingClientRect();
        canvas.width = Math.max(1, Math.round(box.width * devicePixelRatio));
        canvas.height = Math.max(1, Math.round(box.height * devicePixelRatio));
    }

    /** The edit as dragged, drawn on the layer, scaled from the picture's pixels. */
    private preview(operation: Drawn): void {
        const canvas = this.canvasRef().nativeElement;
        const context = canvas.getContext('2d');
        if (!context) return;
        const { width, height } = this.size();
        context.setTransform(1, 0, 0, 1, 0, 0);
        context.clearRect(0, 0, canvas.width, canvas.height);
        context.setTransform(canvas.width / width, 0, 0, canvas.height / height, 0, 0);
        if (operation.kind === 'text') drawText(context, operation);
        else drawShape(context, operation);
    }
}

function near([ax, ay]: Point, [bx, by]: Point, reach: number): boolean {
    return Math.hypot(ax - bx, ay - by) <= reach;
}

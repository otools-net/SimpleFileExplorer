import { describeEdit, EditOperation, Rect, ShapeOperation, TextOperation } from './edits';
import { Point } from './shape-edits';
import { LINE_HEIGHT, textFont } from './text-edits';

/** An edit drawn over the picture, which the select tool can move, change or delete. */
export type Drawn = ShapeOperation | TextOperation;

export function isDrawn(operation: EditOperation | undefined): operation is Drawn {
    return operation?.kind === 'shape' || operation?.kind === 'text';
}

/**
 * The first edit that can still be selected: those after the last crop, turn or flip. These change the picture under
 * the shapes drawn before them, which are then part of it.
 */
export function firstMovable(operations: readonly EditOperation[]): number {
    for (let index = operations.length - 1; index >= 0; index--) if (!isDrawn(operations[index])) return index + 1;
    return 0;
}

/** The width of a text's widest line, in the picture's pixels (measured with its font). */
export type TextMeasure = (operation: TextOperation) => number;

let measuring: CanvasRenderingContext2D | null = null;

/** Measures a text on a canvas of its own (not drawn): its widest line, in its font. */
export const measureText: TextMeasure = (operation) => {
    measuring ??= document.createElement('canvas').getContext('2d');
    const context = measuring;
    if (!context) return operation.lines.reduce((widest, line) => Math.max(widest, line.length), 0) * operation.size;
    context.font = textFont(operation.size);
    return Math.max(...operation.lines.map((line) => context.measureText(line).width));
};

/** The box an edit covers on the picture, its line's width included. */
export function boundsOf(operation: Drawn, measure: TextMeasure = measureText): Rect {
    if (operation.kind === 'text') {
        const [x, y] = operation.position;
        const height = operation.size * LINE_HEIGHT * (operation.lines.length - 1) + operation.size;
        return { x, y, width: measure(operation), height };
    }
    const xs = operation.points.map((point) => point[0]);
    const ys = operation.points.map((point) => point[1]);
    const half = operation.width / 2;
    const x = Math.min(...xs) - half;
    const y = Math.min(...ys) - half;
    return { x, y, width: Math.max(...xs) + half - x, height: Math.max(...ys) + half - y };
}

/**
 * The topmost edit under `point` among those from `from` on, or null: within `tolerance` pixels of a line, an arrow,
 * a pen stroke or the outline of an empty box; inside a filled box or a text.
 */
export function hitTest(
    operations: readonly EditOperation[],
    from: number,
    point: Point,
    tolerance: number,
    measure: TextMeasure = measureText,
): number | null {
    for (let index = operations.length - 1; index >= from; index--) {
        const operation = operations[index];
        if (isDrawn(operation) && hits(operation, point, tolerance, measure)) return index;
    }
    return null;
}

function hits(operation: Drawn, point: Point, tolerance: number, measure: TextMeasure): boolean {
    if (operation.kind === 'text') return inside(boundsOf(operation, measure), point, tolerance);
    const reach = tolerance + operation.width / 2;
    const { points } = operation;
    const [start, end] = [points[0], points[points.length - 1]];
    switch (operation.shape) {
        case 'line':
        case 'arrow':
            return toSegment(point, start, end) <= reach;
        case 'pen':
            return points.some((each, i) => toSegment(point, points[Math.max(0, i - 1)], each) <= reach);
        case 'rect':
            return operation.fill
                ? inside(boxOf(start, end), point, reach)
                : toRectEdge(point, boxOf(start, end)) <= reach;
        case 'ellipse':
            return onEllipse(point, boxOf(start, end), reach, operation.fill);
    }
}

/** The edit moved by `dx`, `dy` pixels of the picture. */
export function moved(operation: Drawn, dx: number, dy: number): Drawn {
    const shift = ([x, y]: Point): Point => [Math.round(x + dx), Math.round(y + dy)];
    return operation.kind === 'text'
        ? { ...operation, position: shift(operation.position) }
        : { ...operation, points: operation.points.map(shift) };
}

/** The points that can be dragged to reshape an edit: a line's ends, a box's corners. None for a pen or a text. */
export function handlesOf(operation: Drawn): Point[] {
    if (operation.kind === 'text' || operation.shape === 'pen') return [];
    return [operation.points[0], operation.points[operation.points.length - 1]];
}

/** The edit with its handle `handle` (0: the start, 1: the end) at `point`. */
export function withHandle(operation: ShapeOperation, handle: 0 | 1, point: Point): ShapeOperation {
    const [start, end] = [operation.points[0], operation.points[operation.points.length - 1]];
    return { ...operation, points: handle === 0 ? [point, end] : [start, point] };
}

/** What Undo names after a change made with the select tool. */
export function changeLabel(operation: Drawn, change: 'moved' | 'changed' | 'deleted'): string {
    const edit = describeEdit(operation);
    if (change === 'moved') return $localize`${edit}:edit: moved`;
    if (change === 'deleted') return $localize`${edit}:edit: deleted`;
    return $localize`${edit}:edit: changed`;
}

function boxOf(start: Point, end: Point): Rect {
    const x = Math.min(start[0], end[0]);
    const y = Math.min(start[1], end[1]);
    return { x, y, width: Math.abs(end[0] - start[0]), height: Math.abs(end[1] - start[1]) };
}

function inside(box: Rect, [x, y]: Point, margin: number): boolean {
    return (
        x >= box.x - margin &&
        x <= box.x + box.width + margin &&
        y >= box.y - margin &&
        y <= box.y + box.height + margin
    );
}

/** The distance from `point` to the segment from `a` to `b`. */
function toSegment([x, y]: Point, [ax, ay]: Point, [bx, by]: Point): number {
    const length = (bx - ax) ** 2 + (by - ay) ** 2;
    const t = length ? Math.max(0, Math.min(1, ((x - ax) * (bx - ax) + (y - ay) * (by - ay)) / length)) : 0;
    return Math.hypot(x - (ax + t * (bx - ax)), y - (ay + t * (by - ay)));
}

function toRectEdge(point: Point, box: Rect): number {
    const corners: Point[] = [
        [box.x, box.y],
        [box.x + box.width, box.y],
        [box.x + box.width, box.y + box.height],
        [box.x, box.y + box.height],
    ];
    return Math.min(...corners.map((corner, i) => toSegment(point, corner, corners[(i + 1) % 4])));
}

/** On the ellipse's outline within `reach` (approximately: along its radius), or inside it when filled. */
function onEllipse([x, y]: Point, box: Rect, reach: number, filled: boolean): boolean {
    const rx = box.width / 2;
    const ry = box.height / 2;
    if (!rx || !ry) return false;
    const distance = Math.hypot((x - box.x - rx) / rx, (y - box.y - ry) / ry);
    return filled ? distance <= 1 + reach / Math.min(rx, ry) : Math.abs(distance - 1) * Math.min(rx, ry) <= reach;
}

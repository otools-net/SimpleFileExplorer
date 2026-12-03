import { getStroke } from 'perfect-freehand';
import type { EditKind, ShapeOperation } from './edits';

/** A point of the picture, in its pixels. */
export type Point = [number, number];

/** The angle between an arrow's shaft and each side of its head. */
const HEAD_ANGLE = Math.PI / 7;

/**
 * A shape drawn over the picture: a line, an arrow, a rectangle, an ellipse (each from its first to its last point),
 * or a pen stroke through all its points. The picture keeps its size.
 */
export const SHAPE: EditKind<ShapeOperation> = {
    size: (_operation, input) => ({ ...input }),
    draw: (context, input, operation) => {
        context.drawImage(input, 0, 0);
        drawShape(context, operation);
    },
    describe: ({ shape }) => SHAPE_NAMES[shape](),
};

const SHAPE_NAMES: Record<ShapeOperation['shape'], () => string> = {
    line: () => $localize`Line`,
    arrow: () => $localize`Arrow`,
    rect: () => $localize`Rectangle`,
    ellipse: () => $localize`Ellipse`,
    pen: () => $localize`Pen stroke`,
};

/** Draws `shape` on `context`, in the picture's pixels (also the live preview, on a scaled context). */
export function drawShape(context: CanvasRenderingContext2D, shape: ShapeOperation): void {
    const { points, colour, width } = shape;
    if (!points.length) return;
    context.save();
    context.strokeStyle = colour;
    context.fillStyle = colour;
    context.lineWidth = width;
    context.lineCap = 'round';
    context.lineJoin = 'round';
    const [start, end] = [points[0], points[points.length - 1]];
    if (shape.shape === 'pen') drawPen(context, points, width);
    else if (shape.shape === 'line') strokeLine(context, start, end);
    else if (shape.shape === 'arrow') drawArrow(context, start, end, width);
    else drawBox(context, shape, start, end);
    context.restore();
}

/** A rectangle or an ellipse in the box between two corners, filled or only outlined. */
function drawBox(context: CanvasRenderingContext2D, shape: ShapeOperation, start: Point, end: Point): void {
    const x = Math.min(start[0], end[0]);
    const y = Math.min(start[1], end[1]);
    const w = Math.abs(end[0] - start[0]);
    const h = Math.abs(end[1] - start[1]);
    context.beginPath();
    if (shape.shape === 'rect') context.rect(x, y, w, h);
    else context.ellipse(x + w / 2, y + h / 2, w / 2, h / 2, 0, 0, Math.PI * 2);
    if (shape.fill) context.fill();
    else context.stroke();
}

function strokeLine(context: CanvasRenderingContext2D, start: Point, end: Point): void {
    context.beginPath();
    context.moveTo(...start);
    context.lineTo(...end);
    context.stroke();
}

/** A line with a filled head at its end, sized from the line's width. */
function drawArrow(context: CanvasRenderingContext2D, start: Point, end: Point, width: number): void {
    const angle = Math.atan2(end[1] - start[1], end[0] - start[0]);
    const head = Math.max(12, width * 4);
    // The shaft stops inside the head, so its round end doesn't show past the point.
    const shaftEnd: Point = [end[0] - Math.cos(angle) * head * 0.6, end[1] - Math.sin(angle) * head * 0.6];
    strokeLine(context, start, shaftEnd);
    context.beginPath();
    context.moveTo(...end);
    context.lineTo(end[0] - head * Math.cos(angle - HEAD_ANGLE), end[1] - head * Math.sin(angle - HEAD_ANGLE));
    context.lineTo(end[0] - head * Math.cos(angle + HEAD_ANGLE), end[1] - head * Math.sin(angle + HEAD_ANGLE));
    context.closePath();
    context.fill();
}

/** A pen stroke: the outline perfect-freehand makes around the points, smoothed, filled. */
function drawPen(context: CanvasRenderingContext2D, points: readonly Point[], width: number): void {
    const outline = getStroke(points as Point[], { size: width, thinning: 0.4, smoothing: 0.5, streamline: 0.5 });
    if (outline.length < 2) return;
    context.beginPath();
    context.moveTo(outline[0][0], outline[0][1]);
    for (const [x, y] of outline.slice(1)) context.lineTo(x, y);
    context.closePath();
    context.fill();
}

/**
 * The end of a drag from `start` to `end` with Shift held: lines and arrows at a multiple of 45°, boxes and ellipses
 * square.
 */
export function constrain(shape: ShapeOperation['shape'], start: Point, end: Point): Point {
    const dx = end[0] - start[0];
    const dy = end[1] - start[1];
    if (shape === 'rect' || shape === 'ellipse') {
        const side = Math.max(Math.abs(dx), Math.abs(dy));
        return [start[0] + side * Math.sign(dx || 1), start[1] + side * Math.sign(dy || 1)];
    }
    if (shape === 'pen') return end;
    const step = Math.PI / 4;
    const angle = Math.round(Math.atan2(dy, dx) / step) * step;
    const length = Math.hypot(dx, dy);
    return [start[0] + Math.round(Math.cos(angle) * length), start[1] + Math.round(Math.sin(angle) * length)];
}

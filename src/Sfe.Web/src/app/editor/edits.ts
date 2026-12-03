import { InjectionToken } from '@angular/core';
import { Point, SHAPE } from './shape-edits';
import { TEXT } from './text-edits';
import { FLIP, ROTATE } from './turn-edits';

/*
 * The picture editor's edits. Each edit is an operation (a kind and its parameters) that the browser applies in turn
 * on a canvas (renderEdits); the server only stores the encoded result, as a new file. A new kind of edit adds its
 * operation to `EditOperation` and its handler to EDIT_KINDS (in a file of its own: turn-edits.ts...), and a tool to
 * EDITOR_TOOLS (or its kind to a tool's `kinds`): the history, the undo, the preview and the save follow.
 */

export interface Size {
    width: number;
    height: number;
}

/** A part of a picture, in its pixels. */
export interface Rect extends Size {
    x: number;
    y: number;
}

/** Keeps `rect` of the picture. */
export interface CropOperation {
    kind: 'crop';
    rect: Rect;
}

/** Turns the picture by quarter turns, clockwise: 1 right, 2 upside down, 3 left. */
export interface RotateOperation {
    kind: 'rotate';
    turns: 1 | 2 | 3;
}

/** Mirrors the picture: left to right (`horizontal`) or top to bottom (`vertical`). */
export interface FlipOperation {
    kind: 'flip';
    axis: 'horizontal' | 'vertical';
}

/** A shape drawn over the picture, in its pixels: from the first point to the last, or through all of them (pen). */
export interface ShapeOperation {
    kind: 'shape';
    shape: 'line' | 'arrow' | 'rect' | 'ellipse' | 'pen';
    points: Point[];
    /** A CSS colour (`#rrggbb`). */
    colour: string;
    /** The line's width, in the picture's pixels. */
    width: number;
    /** A rectangle or an ellipse filled with the colour, not only outlined. */
    fill: boolean;
}

/** Lines of text written on the picture, from their top left corner, in its pixels. */
export interface TextOperation {
    kind: 'text';
    position: Point;
    lines: string[];
    /** The letters' size, in the picture's pixels. */
    size: number;
    /** A CSS colour (`#rrggbb`). */
    colour: string;
    /** On a box of the opposite tone, to read on any picture. */
    background: boolean;
}

export type EditOperation = CropOperation | RotateOperation | FlipOperation | ShapeOperation | TextOperation;

export type EditKindName = EditOperation['kind'];

/** How a kind of edit changes a picture. */
export interface EditKind<T extends EditOperation> {
    /** The size of the picture after the edit. */
    size(operation: T, input: Size): Size;
    /** Draws `input`, edited, on `context`, whose canvas already has the size `size` gives. */
    draw(context: CanvasRenderingContext2D, input: CanvasImageSource, operation: T, inputSize: Size): void;
    /** The edit in a few words, for the editor's history ("Crop to 800 × 600"). */
    describe(operation: T): string;
}

export const EDIT_KINDS: { [K in EditKindName]: EditKind<Extract<EditOperation, { kind: K }>> } = {
    crop: {
        size: (operation) => ({ width: operation.rect.width, height: operation.rect.height }),
        draw: (context, input, { rect }) =>
            context.drawImage(input, rect.x, rect.y, rect.width, rect.height, 0, 0, rect.width, rect.height),
        describe: ({ rect }) => $localize`Crop to ${rect.width}:width: × ${rect.height}:height:`,
    },
    rotate: ROTATE,
    flip: FLIP,
    shape: SHAPE,
    text: TEXT,
};

/** The editor's tools, each a button of its tool strip. */
export type ToolId = 'select' | 'crop' | 'rotate' | ShapeOperation['shape'] | 'text';

/** A tool of the editor: the edits it makes, its button (its name, its hint with the key) and its shortcut. */
export interface EditorTool {
    id: ToolId;
    kinds: readonly EditKindName[];
    label: string;
    hint: string;
    icon: string;
    key: string;
}

export const EDITOR_TOOLS: readonly EditorTool[] = [
    {
        id: 'select',
        kinds: [],
        label: $localize`Select`,
        hint: $localize`Select a shape or a text drawn since the last crop or turn, to move it, change it or \
delete it (V).`,
        icon: 'select',
        key: 'V',
    },
    {
        id: 'crop',
        kinds: ['crop'],
        label: $localize`Crop`,
        hint: $localize`Crop the picture (C).`,
        icon: 'crop',
        key: 'C',
    },
    {
        id: 'rotate',
        kinds: ['rotate', 'flip'],
        label: $localize`Rotate and flip`,
        hint: $localize`Turn the picture a quarter turn, or mirror it (R).`,
        icon: 'rotate-right',
        key: 'R',
    },
    {
        id: 'pen',
        kinds: ['shape'],
        label: $localize`Pen`,
        hint: $localize`Draw freely on the picture (P).`,
        icon: 'pen',
        key: 'P',
    },
    {
        id: 'line',
        kinds: ['shape'],
        label: $localize`Line`,
        hint: $localize`Draw a straight line. Hold Shift to keep it at a multiple of 45° (L).`,
        icon: 'line',
        key: 'L',
    },
    {
        id: 'arrow',
        kinds: ['shape'],
        label: $localize`Arrow`,
        hint: $localize`Draw an arrow, from where it starts to where it points. Hold Shift to keep it straight (A).`,
        icon: 'arrow',
        key: 'A',
    },
    {
        id: 'rect',
        kinds: ['shape'],
        label: $localize`Rectangle`,
        hint: $localize`Draw a rectangle. Hold Shift to draw a square (B).`,
        icon: 'rect',
        key: 'B',
    },
    {
        id: 'ellipse',
        kinds: ['shape'],
        label: $localize`Ellipse`,
        hint: $localize`Draw an ellipse. Hold Shift to draw a circle (O).`,
        icon: 'ellipse',
        key: 'O',
    },
    {
        id: 'text',
        kinds: ['text'],
        label: $localize`Text`,
        hint: $localize`Write on the picture: click where the text starts (T).`,
        icon: 'text',
        key: 'T',
    },
];

/** The tools that draw a shape. */
export function isShapeTool(tool: ToolId | null): tool is ShapeOperation['shape'] {
    return tool === 'pen' || tool === 'line' || tool === 'arrow' || tool === 'rect' || tool === 'ellipse';
}

function kindOf<T extends EditOperation>(operation: T): EditKind<T> {
    return EDIT_KINDS[operation.kind] as EditKind<T>;
}

/** One edit as the list of edits names it ("Rotate right"). */
export function describeEdit(operation: EditOperation): string {
    return kindOf(operation).describe(operation);
}

/** The size of a picture of `input` size once `operations` are applied. */
export function editedSize(input: Size, operations: readonly EditOperation[]): Size {
    return operations.reduce((size, operation) => kindOf(operation).size(operation, size), {
        width: input.width,
        height: input.height,
    });
}

/** The browser cannot draw a canvas that large (each has its own limit), or has no memory left for it. */
export class CanvasTooLargeError extends Error {
    constructor(size: Size) {
        super($localize`This browser can't edit a picture of ${size.width}:width: × ${size.height}:height: pixels.`);
    }
}

/**
 * `source` (of `size`) with `operations` applied in turn, on a canvas of its own: a copy of `source` without
 * operations. Each step draws on a new canvas, from the original's pixels for the first one.
 */
export function renderEdits(
    source: CanvasImageSource,
    size: Size,
    operations: readonly EditOperation[],
    createCanvas: () => HTMLCanvasElement = () => document.createElement('canvas'),
): HTMLCanvasElement {
    let current: CanvasImageSource = source;
    let currentSize: Size = size;
    let canvas = createCanvas();
    for (const [index, operation] of (operations.length ? operations : [null]).entries()) {
        const next = operation ? kindOf(operation).size(operation, currentSize) : currentSize;
        if (index > 0) canvas = createCanvas();
        canvas.width = next.width;
        canvas.height = next.height;
        const context = canvas.getContext('2d');
        if (!context) throw new CanvasTooLargeError(next);
        if (operation) kindOf(operation).draw(context, current, operation, currentSize);
        else context.drawImage(current, 0, 0);
        current = canvas;
        currentSize = next;
    }
    return canvas;
}

/** What a canvas can encode, and so what the editor saves. */
export type EditedType = 'image/jpeg' | 'image/png' | 'image/webp';

/** The format of the original when a canvas can write it; PNG (lossless) for the others (GIF, BMP, TIFF, AVIF...). */
export function outputType(name: string): EditedType {
    const extension = name.slice(name.lastIndexOf('.') + 1).toLowerCase();
    return extension === 'jpg' || extension === 'jpeg' || extension === 'jpe'
        ? 'image/jpeg'
        : extension === 'webp'
          ? 'image/webp'
          : 'image/png';
}

/**
 * The canvas encoded as `type`, `quality` (1-100) applying to JPEG and WebP. A browser that can't write the type
 * writes PNG instead (Safari and WebP): the server names the file after what it receives.
 */
export function encode(canvas: HTMLCanvasElement, type: EditedType, quality: number): Promise<Blob> {
    return new Promise((resolve, reject) =>
        canvas.toBlob(
            (blob) => (blob ? resolve(blob) : reject(new CanvasTooLargeError(canvas))),
            type,
            Math.min(1, Math.max(0.01, quality / 100)),
        ),
    );
}

/** Loads and decodes a picture (EXIF orientation applied, as the viewer shows it). */
export function loadPicture(url: string): Promise<HTMLImageElement> {
    const image = new Image();
    image.decoding = 'async';
    image.src = url;
    return image.decode().then(() => image);
}

/** How the editor loads pictures (tests give it pictures of their own: jsdom loads none). */
export const PICTURE_LOADER = new InjectionToken<(url: string) => Promise<HTMLImageElement>>('PICTURE_LOADER', {
    providedIn: 'root',
    factory: () => loadPicture,
});

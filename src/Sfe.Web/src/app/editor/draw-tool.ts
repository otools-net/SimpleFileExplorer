import { signal } from '@angular/core';
import { readPreference, writePreference } from '../core/browser/preferences';
import { ShapeOperation, Size, TextOperation } from './edits';
import { Point } from './shape-edits';

/** The colours offered as swatches; any other comes from the browser's colour picker. */
export const COLOURS: readonly { value: string; label: () => string }[] = [
    { value: '#e53935', label: () => $localize`:a colour:Red` },
    { value: '#fb8c00', label: () => $localize`:a colour:Orange` },
    { value: '#fdd835', label: () => $localize`:a colour:Yellow` },
    { value: '#43a047', label: () => $localize`:a colour:Green` },
    { value: '#1e88e5', label: () => $localize`:a colour:Blue` },
    { value: '#8e24aa', label: () => $localize`:a colour:Purple` },
    { value: '#ffffff', label: () => $localize`:a colour:White` },
    { value: '#000000', label: () => $localize`:a colour:Black` },
];

/**
 * The widths offered, as a share of the picture's longer side: a line looks as thick on a small picture as on a large
 * one (a "medium" line is 16 px on a 4000 px photo, 4 px on a 1000 px screenshot).
 */
export const SIZES: readonly { share: number; label: () => string }[] = [
    { share: 0.002, label: () => $localize`:a line's width:Thin` },
    { share: 0.004, label: () => $localize`:a line's width:Medium` },
    { share: 0.008, label: () => $localize`:a line's width:Thick` },
    { share: 0.016, label: () => $localize`:a line's width:Very thick` },
];

/** The sizes of text offered, as a share of the picture's longer side. */
export const TEXT_SIZES: readonly { share: number; label: () => string }[] = [
    { share: 0.025, label: () => $localize`:a text's size:Small` },
    { share: 0.04, label: () => $localize`:a text's size:Medium` },
    { share: 0.06, label: () => $localize`:a text's size:Large` },
    { share: 0.09, label: () => $localize`:a text's size:Very large` },
];

const COLOUR_KEY = 'sfe.editor.colour';
const TEXT_SIZE_KEY = 'sfe.editor.textSize';
const BACKGROUND_KEY = 'sfe.editor.textBackground';
const SIZE_KEY = 'sfe.editor.size';
const FILL_KEY = 'sfe.editor.fill';

/**
 * What the drawing tools share (pen, line, arrow, rectangle, ellipse, text): the colour, the width, whether boxes are
 * filled, the text's size and background, remembered by this browser; and the edits made with them.
 */
export class DrawTool {
    readonly colour = signal(validColour(readPreference(COLOUR_KEY)) ?? COLOURS[0].value);
    readonly size = signal(validIndex(readPreference(SIZE_KEY), SIZES) ?? 1);
    readonly fill = signal(readPreference(FILL_KEY) === '1');
    readonly textSize = signal(validIndex(readPreference(TEXT_SIZE_KEY), TEXT_SIZES) ?? 1);
    /** Text on a box of the opposite tone: on at first. */
    readonly background = signal(readPreference(BACKGROUND_KEY) !== '0');

    setColour(colour: string): void {
        const valid = validColour(colour);
        if (!valid) return;
        this.colour.set(valid);
        writePreference(COLOUR_KEY, valid);
    }

    setSize(index: number): void {
        if (!SIZES[index]) return;
        this.size.set(index);
        writePreference(SIZE_KEY, String(index));
    }

    setFill(fill: boolean): void {
        this.fill.set(fill);
        writePreference(FILL_KEY, fill ? '1' : '0');
    }

    setTextSize(index: number): void {
        if (!TEXT_SIZES[index]) return;
        this.textSize.set(index);
        writePreference(TEXT_SIZE_KEY, String(index));
    }

    setBackground(background: boolean): void {
        this.background.set(background);
        writePreference(BACKGROUND_KEY, background ? '1' : '0');
    }

    /** The size of text on a picture of `picture` size, in its pixels (at least 10). */
    letters(picture: Size): number {
        return Math.max(10, Math.round(Math.max(picture.width, picture.height) * TEXT_SIZES[this.textSize()].share));
    }

    /** The edit writing `lines` from `position` with the current colour, size and background. */
    textOperation(position: [number, number], lines: string[], picture: Size): TextOperation {
        return {
            kind: 'text',
            position,
            lines,
            size: this.letters(picture),
            colour: this.colour(),
            background: this.background(),
        };
    }

    /** The choices of an edit already drawn, made the current ones (it was selected): its colour, width, fill... */
    adopt(operation: ShapeOperation | TextOperation, picture: Size): void {
        this.setColour(operation.colour);
        if (operation.kind === 'text') {
            this.setTextSize(nearest(TEXT_SIZES, picture, operation.size));
            this.setBackground(operation.background);
        } else {
            this.setSize(nearest(SIZES, picture, operation.width));
            if (operation.shape === 'rect' || operation.shape === 'ellipse') this.setFill(operation.fill);
        }
    }

    /** `operation` with the current choices: the colour and the width or size; the fill or background. */
    restyle<T extends ShapeOperation | TextOperation>(operation: T, picture: Size): T {
        if (operation.kind === 'text')
            return { ...operation, colour: this.colour(), size: this.letters(picture), background: this.background() };
        const boxed = operation.shape === 'rect' || operation.shape === 'ellipse';
        return { ...operation, colour: this.colour(), width: this.width(picture), fill: boxed && this.fill() };
    }

    /** The width of a line on a picture of `picture` size, in its pixels (at least 2). */
    width(picture: Size): number {
        return Math.max(2, Math.round(Math.max(picture.width, picture.height) * SIZES[this.size()].share));
    }

    /** The edit drawing `shape` through `points` with the current colour, width and fill. */
    operation(shape: ShapeOperation['shape'], points: Point[], picture: Size): ShapeOperation {
        const boxed = shape === 'rect' || shape === 'ellipse';
        return {
            kind: 'shape',
            shape,
            points,
            colour: this.colour(),
            width: this.width(picture),
            fill: boxed && this.fill(),
        };
    }
}

/** The choice of `list` whose size on `picture` is the nearest to `pixels`. */
function nearest(list: readonly { share: number }[], picture: Size, pixels: number): number {
    const side = Math.max(picture.width, picture.height);
    const distances = list.map(({ share }) => Math.abs(side * share - pixels));
    return distances.indexOf(Math.min(...distances));
}

function validColour(value: string | null): string | null {
    return value && /^#[0-9a-f]{6}$/i.test(value) ? value.toLowerCase() : null;
}

function validIndex(value: string | null, list: readonly unknown[]): number | null {
    const index = Number(value);
    return value !== null && Number.isInteger(index) && list[index] ? index : null;
}

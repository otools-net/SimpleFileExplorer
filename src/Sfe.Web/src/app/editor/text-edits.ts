import type { EditKind, TextOperation } from './edits';

/** The space between two lines, as a share of the text's size. */
export const LINE_HEIGHT = 1.25;
/** The background box's margin around the text, as a share of its size. */
const PADDING = 0.3;

/** The font of a text of `size` pixels: the system's own sans-serif (no font is downloaded). */
export function textFont(size: number): string {
    return `600 ${size}px system-ui, -apple-system, "Segoe UI", Roboto, sans-serif`;
}

/**
 * Lines of text written on the picture from their top left corner, in a colour, on a box of the opposite tone when
 * `background` is on (dark text on white, light text on black), so that it reads on any picture.
 */
export const TEXT: EditKind<TextOperation> = {
    size: (_operation, input) => ({ ...input }),
    draw: (context, input, operation) => {
        context.drawImage(input, 0, 0);
        drawText(context, operation);
    },
    describe: ({ lines }) => {
        const text = lines.join(' ');
        return $localize`Text “${text.length > 24 ? `${text.slice(0, 23)}…` : text}:text:”`;
    },
};

export function drawText(context: CanvasRenderingContext2D, operation: TextOperation): void {
    const { position, lines, size, colour, background } = operation;
    const [x, y] = position;
    const step = size * LINE_HEIGHT;
    context.save();
    context.font = textFont(size);
    context.textBaseline = 'top';
    if (background) {
        const width = Math.max(...lines.map((line) => context.measureText(line).width));
        const pad = size * PADDING;
        context.fillStyle = isLight(colour) ? 'rgb(0 0 0 / 0.72)' : 'rgb(255 255 255 / 0.85)';
        context.fillRect(x - pad, y - pad, width + pad * 2, step * lines.length + pad * 2 - (step - size));
    }
    context.fillStyle = colour;
    lines.forEach((line, index) => context.fillText(line, x, y + index * step));
    context.restore();
}

/** A colour that is light (yellow, white…): the background behind it is dark. */
export function isLight(colour: string): boolean {
    const value = Number.parseInt(colour.slice(1), 16);
    const [r, g, b] = [(value >> 16) & 255, (value >> 8) & 255, value & 255];
    return 0.299 * r + 0.587 * g + 0.114 * b > 150;
}

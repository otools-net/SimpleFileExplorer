import type { EditKind, FlipOperation, RotateOperation } from './edits';

/** Turns the picture by quarter turns, clockwise (1: right, 2: upside down, 3: left). */
export const ROTATE: EditKind<RotateOperation> = {
    size: ({ turns }, input) => (turns % 2 ? { width: input.height, height: input.width } : { ...input }),
    draw: (context, input, { turns }, inputSize) => {
        const { width, height } = inputSize;
        // Moves the origin to where the input's top left corner lands, then turns around it.
        if (turns === 1) context.translate(height, 0);
        else if (turns === 2) context.translate(width, height);
        else context.translate(0, width);
        context.rotate((turns * Math.PI) / 2);
        context.drawImage(input, 0, 0);
    },
    describe: ({ turns }) =>
        turns === 1 ? $localize`Rotate right` : turns === 3 ? $localize`Rotate left` : $localize`Rotate 180°`,
};

/** Mirrors the picture, left to right (`horizontal`) or top to bottom (`vertical`). */
export const FLIP: EditKind<FlipOperation> = {
    size: (_operation, input) => ({ ...input }),
    draw: (context, input, { axis }, { width, height }) => {
        if (axis === 'horizontal') {
            context.translate(width, 0);
            context.scale(-1, 1);
        } else {
            context.translate(0, height);
            context.scale(1, -1);
        }
        context.drawImage(input, 0, 0);
    },
    describe: ({ axis }) => (axis === 'horizontal' ? $localize`Flip horizontally` : $localize`Flip vertically`),
};

import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { COLOURS, DrawTool, SIZES, TEXT_SIZES } from './draw-tool';
import { ShapeOperation } from './edits';

/**
 * The drawing tools' options, in the options bar: the colour (swatches, and the browser's picker for any other), the
 * line's width and Fill for a rectangle or an ellipse; for text, its size and Background. The choices are kept by
 * `DrawTool` for all drawing tools.
 */
@Component({
    selector: 'sfe-draw-options',
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { style: 'display: contents' },
    templateUrl: './draw-options.component.html',
})
export class DrawOptionsComponent {
    readonly tool = input.required<DrawTool>();
    /** The drawing tool in use: a shape, or text. */
    readonly shape = input.required<ShapeOperation['shape'] | 'text'>();
    /** A choice was made (the select tool applies it to the edit selected). */
    readonly changed = output<void>();

    protected readonly colours = COLOURS;
    protected readonly sizes = SIZES;
    protected readonly textSizes = TEXT_SIZES;
    protected readonly boxed = computed(() => this.shape() === 'rect' || this.shape() === 'ellipse');
    protected readonly texts = {
        colour: $localize`Colour`,
        other: $localize`Another colour`,
        width: $localize`Line width`,
        textSize: $localize`Text size`,
    };

    /** Runs `change` on the tool, then says so. */
    protected set(change: (tool: DrawTool) => void): void {
        change(this.tool());
        this.changed.emit();
    }

    protected valueOf(event: Event): string {
        return (event.target as HTMLInputElement).value;
    }

    protected checked(event: Event): boolean {
        return (event.target as HTMLInputElement).checked;
    }
}

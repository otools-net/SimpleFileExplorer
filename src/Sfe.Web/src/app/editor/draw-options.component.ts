import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { COLOURS, DrawTool, SIZES } from './draw-tool';
import { ShapeOperation } from './edits';

/**
 * The drawing tools' options, in the options bar: the colour (swatches, and the browser's picker for any other), the
 * line's width, and Fill for a rectangle or an ellipse. The choices are kept by `DrawTool` for all drawing tools.
 */
@Component({
    selector: 'sfe-draw-options',
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { style: 'display: contents' },
    templateUrl: './draw-options.component.html',
})
export class DrawOptionsComponent {
    readonly tool = input.required<DrawTool>();
    readonly shape = input.required<ShapeOperation['shape']>();

    protected readonly colours = COLOURS;
    protected readonly sizes = SIZES;
    protected readonly boxed = computed(() => this.shape() === 'rect' || this.shape() === 'ellipse');
    protected readonly texts = {
        colour: $localize`Colour`,
        other: $localize`Another colour`,
        width: $localize`Line width`,
    };

    protected valueOf(event: Event): string {
        return (event.target as HTMLInputElement).value;
    }

    protected checked(event: Event): boolean {
        return (event.target as HTMLInputElement).checked;
    }
}

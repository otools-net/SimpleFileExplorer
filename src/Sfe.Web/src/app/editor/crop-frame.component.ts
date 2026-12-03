import { ChangeDetectionStrategy, Component, effect, ElementRef, input, viewChild } from '@angular/core';
import { HANDLES } from './crop';
import { CropTool } from './crop-tool';

/**
 * The crop frame over the picture (`CropTool`): drag its sides and corners to size it, inside it to move it, outside
 * it to draw a new one. Placed in percents of the picture's box; its clip reaches past the picture so that the
 * handles on the edges aren't cut.
 */
@Component({
    selector: 'sfe-crop-frame',
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { style: 'display: contents' },
    template: `
        <div class="crop-clip">
            <div
                #layer
                class="crop-layer"
                (pointerdown)="tool().frame.start($event, null)"
                (pointermove)="tool().frame.move($event)"
                (pointerup)="tool().frame.end($event)"
                (pointercancel)="tool().frame.end($event)"
            >
                <div
                    class="crop-frame"
                    [style.left.%]="percent(tool().crop().x, size().width)"
                    [style.top.%]="percent(tool().crop().y, size().height)"
                    [style.width.%]="percent(tool().crop().width, size().width)"
                    [style.height.%]="percent(tool().crop().height, size().height)"
                    (pointerdown)="tool().frame.start($event, 'move')"
                >
                    @for (handle of handles; track handle) {
                        <span
                            class="crop-handle"
                            [attr.data-handle]="handle"
                            (pointerdown)="tool().frame.start($event, handle)"
                        ></span>
                    }
                </div>
            </div>
        </div>
    `,
})
export class CropFrameComponent {
    readonly tool = input.required<CropTool>();
    /** The size of the picture, in pixels. */
    readonly size = input.required<{ width: number; height: number }>();

    protected readonly handles = HANDLES;
    private readonly layer = viewChild.required<ElementRef<HTMLElement>>('layer');

    constructor() {
        // The tool's drags measure this layer while it is shown.
        effect((onCleanup) => {
            const tool = this.tool();
            tool.layer.set(this.layer().nativeElement);
            onCleanup(() => tool.layer.set(undefined));
        });
    }

    protected percent(value: number, total: number): number {
        return total ? (value / total) * 100 : 0;
    }
}

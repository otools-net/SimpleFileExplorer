import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { ASPECTS } from './crop';
import { CropTool } from './crop-tool';
import { cropFields } from './editor-texts';

/**
 * The crop tool's options (`CropTool`): the aspect ratios with their Portrait / Landscape switch, the frame's position
 * and size as numbers, Whole picture, and Apply (which the editor runs: `apply`).
 */
@Component({
    selector: 'sfe-crop-panel',
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { style: 'display: contents' },
    templateUrl: './crop-panel.component.html',
})
export class CropPanelComponent {
    readonly tool = input.required<CropTool>();
    /** The picture is loaded: the controls can be used. */
    readonly ready = input(false);
    /** Apply: crop to the frame. */
    readonly apply = output<void>();

    protected readonly aspects = ASPECTS;
    protected readonly fields = cropFields();

    protected valueOf(event: Event): string {
        return (event.target as HTMLInputElement).value;
    }
}

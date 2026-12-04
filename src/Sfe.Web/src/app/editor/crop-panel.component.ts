import { ChangeDetectionStrategy, Component, computed, ElementRef, inject, input, output, signal } from '@angular/core';
import { IconComponent } from '../shared/icon.component';
import { ASPECTS } from './crop';
import { CropTool } from './crop-tool';
import { cropFields } from './editor-texts';

/**
 * The crop tool's options, in the editor's options bar (`CropTool`): the aspect ratio (a button opening the list of
 * shapes), its Portrait / Landscape switch, the frame's position and size as numbers, Whole picture, and Apply (which
 * the editor runs: `apply`).
 */
@Component({
    selector: 'sfe-crop-panel',
    imports: [IconComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { style: 'display: contents', '(document:pointerdown)': 'closeOutside($event)' },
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
    /** The list of ratios is open. */
    protected readonly ratioMenu = signal(false);
    protected readonly aspectLabel = computed(
        () => ASPECTS.find(([id]) => id === this.tool().aspect())?.[1] ?? this.tool().aspect(),
    );
    private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;

    protected pick(id: string): void {
        this.tool().setAspect(id);
        this.ratioMenu.set(false);
    }

    /** Esc in the list closes it, not the editor. */
    protected closeMenu(event: Event): void {
        event.stopPropagation();
        event.preventDefault();
        this.ratioMenu.set(false);
    }

    /** A press elsewhere closes the list. */
    protected closeOutside(event: Event): void {
        const inside = (event.target as Element | null)?.closest?.('.aspect-pick-wrap');
        if (this.ratioMenu() && !(inside && this.host.contains(inside))) this.ratioMenu.set(false);
    }

    protected valueOf(event: Event): string {
        return (event.target as HTMLInputElement).value;
    }
}

import { ChangeDetectionStrategy, Component, ElementRef, inject, input, signal } from '@angular/core';
import { IconComponent } from '../../shared/icon.component';
import { PlayerMarkers } from './player-markers';

/**
 * The Markers panel of the video player: add a marker where the video is (one's own or for everyone), the markers
 * (a click goes there), and the A-B loop. Inside the player, so that it shows in full screen too; a sheet on phones.
 * It owns its keys (`data-owns-keys`): typing a name doesn't drive the player.
 */
@Component({
    selector: 'sfe-marker-panel',
    imports: [IconComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: {
        class: 'marker-panel phone-sheet',
        role: 'dialog',
        'data-owns-keys': '',
        '[attr.aria-label]': 'texts.markers()',
        '(document:pointerdown)': 'closeOutside($event)',
        '(keydown.escape)': 'markers().open.set(false); $event.stopPropagation()',
    },
    templateUrl: './marker-panel.component.html',
})
export class MarkerPanelComponent {
    readonly markers = input.required<PlayerMarkers>();
    /** Where the video is, to name the marker added (the panel isn't redrawn at each frame: read when it opens). */
    readonly position = input(0);
    protected readonly label = signal('');
    private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;

    protected get texts() {
        return this.markers().texts;
    }

    protected async add(shared: boolean): Promise<void> {
        await this.markers().add(this.label(), shared);
        this.label.set('');
    }

    /** A press outside the panel and its button closes it. */
    protected closeOutside(event: Event): void {
        const target = event.target as Element;
        if (!this.host.contains(target) && !target.closest?.('.player-markers-button')) this.markers().open.set(false);
    }
}

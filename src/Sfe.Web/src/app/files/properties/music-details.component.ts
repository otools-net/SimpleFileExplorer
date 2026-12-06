import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { MusicTags } from '../../core/models/models';

/**
 * The Music section of the properties sheet and of the details panel: what an audio file's tags say, as the index
 * keeps them (agents/docs/features/music-tags.md). Nothing is read from the file here.
 */
@Component({
    selector: 'sfe-music-details',
    changeDetection: ChangeDetectionStrategy.OnPush,
    templateUrl: './music-details.component.html',
})
export class MusicDetailsComponent {
    /** The tags; null when the index hasn't read them, or the file has none. */
    readonly tags = input<MusicTags | null | undefined>(null);

    protected readonly label = $localize`Music`;

    /** "3", or "3 (disc 2)". */
    protected readonly track = computed(() => {
        const tags = this.tags();
        if (!tags?.track) return '';
        return tags.disc ? $localize`${tags.track}:track: (disc ${tags.disc}:disc:)` : String(tags.track);
    });
}

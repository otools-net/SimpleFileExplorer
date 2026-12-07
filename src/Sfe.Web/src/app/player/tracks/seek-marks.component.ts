import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { VideoChapter } from './video-tracks.models';

/** Where a moment is along the bar, from 0 to 1 (`--at` of a mark: seek-marks.css places it as the thumb would be). */
function at(seconds: number, length: number): number {
    return Math.min(Math.max(seconds / length, 0), 1);
}

/**
 * What the seek bar shows over its track: the start of each chapter (a gap). Drawn over the track, the pointer
 * passing through.
 */
@Component({
    selector: 'sfe-seek-marks',
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'seek-marks', 'aria-hidden': 'true' },
    template: `
        @for (start of chapterStarts(); track $index) {
            <span class="seek-chapter" [style.--at]="start"></span>
        }
    `,
})
export class SeekMarksComponent {
    readonly chapters = input<readonly VideoChapter[]>([]);
    /** The video's length in seconds; nothing is drawn while it is unknown. */
    readonly length = input(0);

    /** The chapters after the first (which starts the video): a gap where each starts. */
    protected readonly chapterStarts = computed(() => {
        const length = this.length();
        if (!(length > 0)) return [];
        return this.chapters()
            .filter((chapter) => chapter.start > 0.5 && chapter.start < length)
            .map((chapter) => at(chapter.start, length));
    });
}

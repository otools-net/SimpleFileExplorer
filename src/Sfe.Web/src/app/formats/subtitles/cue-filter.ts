import { computed, signal } from '@angular/core';
import { SubtitleCue } from './subtitles';

/** How long typing pauses before the filter takes what is typed in it. */
const FILTER_DELAY_MS = 200;

/** The filter of `SubtitlesViewComponent`'s cues: what is typed, and the cues whose text or id holds it. */
export class CueFilter {
    readonly query = signal('');
    /** The filter as applied (a moment after typing). */
    private readonly applied = signal('');
    private filterLater: ReturnType<typeof setTimeout> | undefined;

    /** Whether some cues may be left out. */
    readonly filtering = computed(() => !!this.applied().trim());
    /** The cues shown, in the file's order. */
    readonly order = computed(() => {
        const cues = this.cues();
        const needle = this.applied().trim().toLowerCase();
        return needle
            ? cues.filter((cue) => cue.plain.toLowerCase().includes(needle) || cue.id.toLowerCase().includes(needle))
            : cues;
    });

    /**
     * @param cues all the cues of the file, as last parsed.
     * @param backToTop scrolls the list back to its first cue (the cues shown changed).
     */
    constructor(
        private readonly cues: () => readonly SubtitleCue[],
        private readonly backToTop: () => void,
    ) {}

    /** Filters the cues on `query` once typing pauses. */
    set(query: string): void {
        this.query.set(query);
        clearTimeout(this.filterLater);
        this.filterLater = setTimeout(() => {
            this.applied.set(query);
            this.backToTop();
        }, FILTER_DELAY_MS);
    }

    /** The view is gone: no filter runs any more. */
    dispose(): void {
        clearTimeout(this.filterLater);
    }
}

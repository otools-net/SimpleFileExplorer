import {
    afterNextRender,
    ChangeDetectionStrategy,
    Component,
    computed,
    DestroyRef,
    inject,
    input,
    output,
} from '@angular/core';
import { formatDuration } from '../../core/format';

/** How long the Start over offer shows, in milliseconds. */
const OFFER_TIME = 8000;

/**
 * The small note a player shows for a few seconds when it went on from where the file stopped
 * (agents/docs/features/watched-and-resume.md): the position, and a button back to the beginning. It doesn't stop
 * the file from playing.
 */
@Component({
    selector: 'sfe-resume-offer',
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'resume-offer', role: 'status' },
    template: `<span>{{ text() }}</span>
        <button type="button" class="button small" (click)="startOver.emit()" i18n>Start over</button>`,
})
export class ResumeOfferComponent {
    /** Where the file went on from, in seconds. */
    readonly at = input.required<number>();
    readonly startOver = output();
    /** The time is up: the offer goes. */
    readonly dismiss = output();

    protected readonly text = computed(() => $localize`Playing from ${formatDuration(this.at())}:time:.`);

    constructor() {
        const destroyRef = inject(DestroyRef);
        afterNextRender(() => {
            const timer = setTimeout(() => this.dismiss.emit(), OFFER_TIME);
            destroyRef.onDestroy(() => clearTimeout(timer));
        });
    }
}

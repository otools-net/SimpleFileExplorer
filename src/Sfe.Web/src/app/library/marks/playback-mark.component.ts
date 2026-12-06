import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { LibraryItem } from '../../core/models/models';
import { IconComponent } from '../../shared/icon.component';
import { PlaybackMarks } from './playback-marks.service';
import { readDocument } from './read-documents';

/**
 * Over a file's picture on its tile or row (agents/docs/features/watched-and-resume.md): a thin bar showing how far the
 * account played (or read) it, or a tick once it watched (or read) it to the end. Nothing for a file it never played.
 */
@Component({
    selector: 'sfe-playback-mark',
    imports: [IconComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'playback-mark', '[hidden]': '!shown()' },
    template: `@if (watched()) {
            <span class="watched-mark" role="img" [attr.aria-label]="watchedLabel()" [title]="watchedLabel()"
                ><svg sfeIcon="check"></svg
            ></span>
        } @else if (progress(); as share) {
            <span class="playback-bar" role="img" [attr.aria-label]="progressLabel()" [title]="progressLabel()"
                ><span [style.width.%]="share * 100"></span
            ></span>
        }`,
})
export class PlaybackMarkComponent {
    private readonly marks = inject(PlaybackMarks);

    readonly item = input.required<LibraryItem>();

    protected readonly watched = computed(() => this.marks.enabled() && this.marks.watched(this.item()));
    protected readonly progress = computed(() => (this.marks.enabled() ? this.marks.progress(this.item()) : null));
    protected readonly shown = computed(() => this.watched() || this.progress() !== null);
    private readonly document = computed(() => readDocument(this.item()) !== null);
    protected readonly watchedLabel = computed(() =>
        this.document() ? $localize`You have read this document.` : $localize`You have watched this file.`,
    );
    protected readonly progressLabel = computed(() => {
        const percent = Math.round((this.progress() ?? 0) * 100);
        return this.document()
            ? $localize`You have read ${percent}:percent: % of this document.`
            : $localize`You played ${percent}:percent: % of this file.`;
    });
}

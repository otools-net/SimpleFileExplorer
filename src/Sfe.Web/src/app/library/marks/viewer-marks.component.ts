import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { LibraryItem } from '../../core/models/models';
import { IconComponent } from '../../shared/icon.component';
import { FavouriteButtonComponent } from './favourite-button.component';
import { MAX_STARS } from './file-mark.models';
import { FileMarks } from './file-marks.service';
import { starsLabel } from './stars-label';

/**
 * The heart and the five stars of the file shown, in the viewer's bar (keys H and 0 to 5: `FileMarks.runKey`). A click
 * on the stars a file has takes its rating away. Nothing for a file that can't be marked.
 */
@Component({
    selector: 'sfe-viewer-marks',
    imports: [IconComponent, FavouriteButtonComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'viewer-marks', '[hidden]': '!marks.canMark(item())' },
    template: `
        @let file = item();
        @if (file) {
            <button [sfeFavourite]="file" [withKey]="true"></button>
            <span class="rating-stars" role="group" [attr.aria-label]="groupLabel">
                @for (star of starList; track star) {
                    <button
                        type="button"
                        class="rating-star"
                        [class.on]="star <= stars()"
                        [title]="starTitle(star)"
                        [attr.aria-label]="starLabel(star)"
                        [attr.aria-pressed]="star === stars()"
                        (click)="rate(star)"
                    ><svg sfeIcon="star"></svg></button>
                }
            </span>
        }
    `,
})
export class ViewerMarksComponent {
    protected readonly marks = inject(FileMarks);

    readonly item = input<LibraryItem | null>(null);

    protected readonly starList = Array.from({ length: MAX_STARS }, (_, i) => i + 1);
    protected readonly groupLabel = $localize`Rating`;
    protected readonly stars = computed(() => {
        const item = this.item();
        return item ? this.marks.stars(item) : 0;
    });

    protected starTitle(star: number): string {
        return star === this.stars()
            ? $localize`Take the rating away (0).`
            : $localize`Give this file ${star}:count: out of 5 stars (${star}:key:).`;
    }

    protected readonly starLabel = starsLabel;

    protected rate(star: number): void {
        const item = this.item();
        if (item) void this.marks.rate(item, star);
    }
}

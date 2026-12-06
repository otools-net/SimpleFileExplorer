import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { LibraryItem } from '../../core/models/models';
import { IconComponent } from '../../shared/icon.component';
import { FavouriteButtonComponent } from './favourite-button.component';
import { MAX_STARS } from './file-mark.models';
import { FileMarks } from './file-marks.service';
import { starsLabel } from './stars-label';

/**
 * The heart and the five stars of the file shown, in the viewer's bar (keys H and 0 to 5: `FileMarks.runKey`). The
 * heart is the account's own favourite; the stars are the file's rating, the same for everyone in the space. A click
 * on the stars a file has takes its rating away. Without the right to rate, a rating is shown read-only, and nothing is
 * shown for a file without one.
 */
@Component({
    selector: 'sfe-viewer-marks',
    imports: [IconComponent, FavouriteButtonComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'viewer-marks', '[hidden]': '!marks.canFavourite(item()) && !marks.showsStars(item())' },
    template: `
        @let file = item();
        @if (file) {
            <button [sfeFavourite]="file" [withKey]="withKeys()"></button>
            @if (marks.canRate(file)) {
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
            } @else if (marks.showsStars(file)) {
                <span
                    class="rating-stars read-only"
                    role="img"
                    [attr.aria-label]="readOnlyLabel()"
                    [title]="readOnlyLabel()"
                >
                    @for (star of starList; track star) {
                        <span class="rating-star" [class.on]="star <= stars()"><svg sfeIcon="star"></svg></span>
                    }
                </span>
            }
        }
    `,
})
export class ViewerMarksComponent {
    protected readonly marks = inject(FileMarks);

    readonly item = input<LibraryItem | null>(null);
    /** The hints name the viewer's keys (H, 0 to 5); the details panel has none. */
    readonly withKeys = input(true);

    protected readonly starList = Array.from({ length: MAX_STARS }, (_, i) => i + 1);
    protected readonly groupLabel = $localize`Rating`;
    protected readonly stars = computed(() => {
        const item = this.item();
        return item ? this.marks.stars(item) : 0;
    });

    protected readonly readOnlyLabel = computed(
        () =>
            $localize`Rated ${this.stars()}:count: out of 5 stars. The rating is the same for everyone in this space.`,
    );

    protected starTitle(star: number): string {
        if (!this.withKeys())
            return star === this.stars()
                ? $localize`Take the rating away.`
                : $localize`Give this file ${star}:count: out of 5 stars. Everyone in this space sees the same rating.`;
        return star === this.stars()
            ? $localize`Take the rating away (0).`
            : $localize`Give this file ${star}:count: out of 5 stars (${star}:key:). Everyone in this space sees the \
same rating.`;
    }

    protected readonly starLabel = starsLabel;

    protected rate(star: number): void {
        const item = this.item();
        if (item) void this.marks.rate(item, star);
    }
}

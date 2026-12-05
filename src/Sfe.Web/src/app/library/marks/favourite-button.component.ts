import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { LibraryItem } from '../../core/models/models';
import { IconComponent } from '../../shared/icon.component';
import { FileMarks } from './file-marks.service';

/**
 * The heart of a file on its tile or row: filled on the account's favourites, shown always then; else only while the
 * mouse is over the item (`styles/marks.css`), and not at all on touch screens, where the item's menu and the
 * selection bar add favourites (a tap on an empty heart next to the item would be easy to make by mistake).
 */
@Component({
    selector: 'button[sfeFavourite]',
    imports: [IconComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: {
        type: 'button',
        class: 'icon-button small favourite-button',
        '[class.on]': 'on()',
        '[hidden]': '!marks.canFavourite(sfeFavourite())',
        '[title]': 'hint()',
        '[attr.aria-label]': 'label()',
        '[attr.aria-pressed]': 'on()',
        '(click)': 'toggle()',
    },
    template: `<svg sfeIcon="heart"></svg>`,
})
export class FavouriteButtonComponent {
    protected readonly marks = inject(FileMarks);

    readonly sfeFavourite = input.required<LibraryItem>();
    /** The hint names the key (the viewer's H). */
    readonly withKey = input(false);

    protected readonly on = computed(() => this.marks.isFavourite(this.sfeFavourite()));
    protected readonly hint = computed(() => {
        if (this.withKey())
            return this.on()
                ? $localize`Take this file out of your favourites (H).`
                : $localize`Add this file to your favourites (H).`;
        return this.on()
            ? $localize`Take this file out of your favourites.`
            : $localize`Add this file to your favourites.`;
    });
    protected readonly label = computed(() => $localize`In my favourites: “${this.sfeFavourite().name}:name:”`);

    protected toggle(): void {
        void this.marks.toggleFavourite(this.sfeFavourite());
    }
}

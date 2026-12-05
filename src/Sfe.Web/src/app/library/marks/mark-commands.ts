import { inject, Injectable } from '@angular/core';
import { ItemCommand, ItemCommandId, ItemMenuEntry, ItemScope } from '../../files/commands/item-scope';
import { MAX_STARS } from './file-mark.models';
import { FileMarks } from './file-marks.service';
import { starsLabel } from './stars-label';

/**
 * Add to / Remove from my favourites and Rating ▸, for `ItemCommands` (the item menu, the viewer's ⋮, the selection
 * bar).
 * Hidden, not greyed out, where nothing can take them: favourites are an account's own, a rating needs the right to
 * rate, and folders and files of connections have neither.
 */
@Injectable({ providedIn: 'root' })
export class MarkCommands {
    private readonly marks = inject(FileMarks);

    readonly commands: Partial<Record<ItemCommandId, ItemCommand>> = {
        favourite: (scope) => this.favourite(scope),
        rating: (scope) => this.rating(scope),
    };

    /** One file: in or out of the favourites; several: all in, or all out when they all are favourites already. */
    private favourite(scope: ItemScope): ItemMenuEntry | null {
        const files = scope.targets.filter((target) => this.marks.canFavourite(target));
        if (!files.length) return null;
        const remove = files.every((file) => this.marks.isFavourite(file));
        const several = scope.targets.length > 1;
        return {
            id: 'favourite',
            label: remove ? $localize`Remove from my favourites` : $localize`Add to my favourites`,
            icon: 'heart',
            title: this.hint(remove, several, files.length < scope.targets.length),
            run: () =>
                several ? void this.marks.setFavourite(files, !remove) : void this.marks.toggleFavourite(files[0]),
        };
    }

    /** Rating ▸ No rating, 1 star … 5 stars: the one the file has is ticked (none for several files). */
    private rating(scope: ItemScope): ItemMenuEntry | null {
        const files = scope.targets.filter((target) => this.marks.canRate(target));
        if (!files.length) return null;
        const current = scope.targets.length === 1 ? this.marks.stars(files[0]) : -1;
        const choices = Array.from({ length: MAX_STARS + 1 }, (_, stars) => ({
            id: `rating${stars}`,
            label: starsLabel(stars),
            icon: stars ? 'star' : 'close',
            title: stars ? $localize`Give ${stars}:count: out of 5 stars.` : $localize`Take the rating away.`,
            checked: stars === current,
            run: () => void this.marks.rateAll(files, stars),
        }));
        return {
            id: 'rating',
            label: $localize`Rating`,
            icon: 'star',
            title: $localize`Give a rating of one to five stars. Everyone in this space sees the same rating.`,
            submenu: () => choices,
            run: () => undefined,
        };
    }

    private hint(remove: boolean, several: boolean, someLeftOut: boolean): string {
        if (!several)
            return remove
                ? $localize`Take this file out of your favourites.`
                : $localize`Add this file to your favourites.`;
        if (someLeftOut)
            return remove
                ? $localize`Take the selected files out of your favourites. Folders can't be favourites.`
                : $localize`Add the selected files to your favourites. Folders can't be favourites.`;
        return remove
            ? $localize`Take the selected files out of your favourites.`
            : $localize`Add the selected files to your favourites.`;
    }
}

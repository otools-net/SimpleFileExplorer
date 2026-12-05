import { computed, inject, Injectable, signal } from '@angular/core';
import { Api } from '../../core/api/api.service';
import { ConfigService } from '../../core/config.service';
import { ToastService } from '../../core/feedback/toast.service';
import { icu } from '../../core/i18n/icu';
import { LibraryItem } from '../../core/models/models';
import { Rights } from '../../core/rights';
import { isPartial } from '../../files/partial-files';
import { pressed } from '../../keys/key-binding';
import { ListingStore } from '../listing.store';
import { VIEWER_KEYS } from '../viewer/viewer-key-bindings';
import { MAX_MARKED_AT_ONCE, MAX_STARS } from './file-mark.models';

/**
 * The account's favourites and the files' ratings (agents/docs/features/favourites-and-ratings.md): a favourite is the
 * account's own, a rating is one per file for the whole space. The listing's items carry them as the server gave them;
 * what this tab changed since is kept here, by path, and wins. Changes show at once and go back when the server
 * refuses them. Files of connections have none (yet).
 */
@Injectable({ providedIn: 'root' })
export class FileMarks {
    private readonly api = inject(Api);
    private readonly config = inject(ConfigService);
    private readonly store = inject(ListingStore);
    private readonly toasts = inject(ToastService);

    /** The favourites this tab changed, by path. */
    private readonly favourites = signal<ReadonlyMap<string, boolean>>(new Map());
    /** The ratings this tab changed, by path (null: none). */
    private readonly ratings = signal<ReadonlyMap<string, number | null>>(new Map());

    /** The session keeps favourites here: an account with the right, in the library. */
    readonly enabled = computed(() => this.config.can(Rights.favourites) && !this.config.place());
    /** The session may rate files here: in the library, with the right. */
    private readonly rating = computed(() => this.config.can(Rights.rateFiles) && !this.config.place());

    /** `item` can be added to the favourites: a file of the library (not one being written), where the rules allow. */
    canFavourite(item: LibraryItem | null | undefined): item is LibraryItem {
        return this.isLibraryFile(item) && this.enabled() && this.store.can(Rights.favourites, item);
    }

    /** `item` can be rated: a file of the library (not one being written), where the folder rules allow it. */
    canRate(item: LibraryItem | null | undefined): item is LibraryItem {
        return this.isLibraryFile(item) && this.rating() && this.store.can(Rights.rateFiles, item);
    }

    /** The stars of `item` are shown: it can be rated, or it has a rating (shown read-only). */
    showsStars(item: LibraryItem | null | undefined): item is LibraryItem {
        return this.canRate(item) || (this.isLibraryFile(item) && this.stars(item) > 0);
    }

    isFavourite(item: LibraryItem): boolean {
        return this.favourites().get(item.path) ?? Boolean(item.favourite);
    }

    /** Its stars, 0 when not rated. */
    stars(item: LibraryItem): number {
        const changed = this.ratings();
        return (changed.has(item.path) ? changed.get(item.path) : item.rating) ?? 0;
    }

    async toggleFavourite(item: LibraryItem): Promise<void> {
        await this.changeFavourites([item], !this.isFavourite(item));
    }

    /** Gives `item` `stars` (1 to 5); the stars it has already, or 0, take its rating away. */
    async rate(item: LibraryItem, stars: number): Promise<void> {
        const rating = stars === this.stars(item) ? 0 : Math.max(0, Math.min(MAX_STARS, stars));
        await this.changeRatings([item], rating);
    }

    /** Gives every file of `items` `stars` (0: no rating). */
    async rateAll(items: LibraryItem[], stars: number): Promise<void> {
        const files = items.filter((item) => this.canRate(item));
        if (files.length) await this.changeRatings(files, stars);
    }

    /** Adds the files among `items` to the favourites, or takes them out; says how many. */
    async setFavourite(items: LibraryItem[], favourite: boolean): Promise<void> {
        const files = items.filter((item) => this.canFavourite(item));
        if (!files.length) return;
        if (await this.changeFavourites(files, favourite))
            this.toasts.success(
                favourite
                    ? icu(
                          $localize`{count, plural, one {# file added to your favourites.} \
other {# files added to your favourites.}}`,
                          { count: files.length },
                      )
                    : icu(
                          $localize`{count, plural, one {# file taken out of your favourites.} \
other {# files taken out of your favourites.}}`,
                          { count: files.length },
                      ),
            );
    }

    /**
     * The viewer's keys on the file shown: H adds it to the favourites or takes it out, 0 to 5 rate it (0: no rating).
     * False when the key isn't one of them, or the file can't take that change.
     */
    runKey(event: KeyboardEvent, item: LibraryItem): boolean {
        if (pressed(event, VIEWER_KEYS.favourite)) {
            if (!this.canFavourite(item)) return false;
            void this.toggleFavourite(item);
        } else if (pressed(event, VIEWER_KEYS.rate) || pressed(event, VIEWER_KEYS.unrate)) {
            if (!this.canRate(item)) return false;
            void this.changeRatings([item], Number(event.key));
        } else return false;
        return true;
    }

    private isLibraryFile(item: LibraryItem | null | undefined): item is LibraryItem {
        return !!item && item.kind !== 'directory' && !this.config.place() && !isPartial(item);
    }

    /** Shows the change on `items` at once, then saves it; back as it was (and a toast) when that fails. */
    private async changeFavourites(items: LibraryItem[], favourite: boolean): Promise<boolean> {
        const before = items.map((item) => ({ path: item.path, favourite: this.isFavourite(item) }));
        this.showFavourites(items.map((item) => ({ path: item.path, favourite })));
        try {
            for (const paths of batches(items)) this.showFavourites(await this.api.setFavourites({ paths, favourite }));
            return true;
        } catch (error) {
            this.showFavourites(before);
            this.toasts.error($localize`Could not save your favourites: ${(error as Error).message}:reason:`);
            return false;
        }
    }

    /** Shows the rating on `items` at once (0: none), then saves it; back as it was (and a toast) when that fails. */
    private async changeRatings(items: LibraryItem[], stars: number): Promise<boolean> {
        const before = items.map((item) => ({ path: item.path, rating: this.stars(item) || null }));
        this.showRatings(items.map((item) => ({ path: item.path, rating: stars || null })));
        try {
            for (const paths of batches(items)) this.showRatings(await this.api.rateFiles({ paths, rating: stars }));
            return true;
        } catch (error) {
            this.showRatings(before);
            this.toasts.error($localize`Could not save the rating: ${(error as Error).message}:reason:`);
            return false;
        }
    }

    private showFavourites(states: { path: string; favourite: boolean }[]): void {
        this.favourites.update(
            (changed) => new Map([...changed, ...states.map((s) => [s.path, s.favourite] as const)]),
        );
    }

    private showRatings(states: { path: string; rating: number | null }[]): void {
        this.ratings.update((changed) => new Map([...changed, ...states.map((s) => [s.path, s.rating] as const)]));
    }
}

/** The paths of `items`, by batches the server takes at once. */
function batches(items: LibraryItem[]): string[][] {
    const result: string[][] = [];
    for (let start = 0; start < items.length; start += MAX_MARKED_AT_ONCE)
        result.push(items.slice(start, start + MAX_MARKED_AT_ONCE).map((item) => item.path));
    return result;
}

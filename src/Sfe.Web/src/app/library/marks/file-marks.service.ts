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
import { FileMark, MAX_MARKED_AT_ONCE, MAX_STARS } from './file-mark.models';

/**
 * The account's favourites and ratings of the library's files (agents/docs/features/favourites-and-ratings.md). The
 * listing's items carry them as the server gave them; what this tab changed since is kept here, by path, and wins.
 * Changes show at once and go back when the server refuses them. Files of connections have none (yet).
 */
@Injectable({ providedIn: 'root' })
export class FileMarks {
    private readonly api = inject(Api);
    private readonly config = inject(ConfigService);
    private readonly store = inject(ListingStore);
    private readonly toasts = inject(ToastService);

    /** The marks this tab changed, by path. */
    private readonly changed = signal<ReadonlyMap<string, FileMark>>(new Map());

    /** The session keeps favourites and ratings here: an account with the right, in the library. */
    readonly enabled = computed(() => this.config.can(Rights.marks) && !this.config.place());

    /** `item` can be marked: a file of the library (not one being written) where the folder rules allow it. */
    canMark(item: LibraryItem | null | undefined): item is LibraryItem {
        if (!item || item.kind === 'directory' || !this.enabled() || isPartial(item)) return false;
        return this.store.can(Rights.marks, item);
    }

    isFavourite(item: LibraryItem): boolean {
        return this.changed().get(item.path)?.favourite ?? Boolean(item.favourite);
    }

    /** Its stars, 0 when not rated. */
    stars(item: LibraryItem): number {
        const mark = this.changed().get(item.path);
        return (mark ? mark.rating : item.rating) ?? 0;
    }

    async toggleFavourite(item: LibraryItem): Promise<void> {
        await this.change([item], { favourite: !this.isFavourite(item) });
    }

    /** Gives `item` `stars` (1 to 5); the stars it has already, or 0, take its rating away. */
    async rate(item: LibraryItem, stars: number): Promise<void> {
        const rating = stars === this.stars(item) ? 0 : Math.max(0, Math.min(MAX_STARS, stars));
        await this.change([item], { rating });
    }

    /** Gives every file of `items` `stars` (0: no rating). */
    async rateAll(items: LibraryItem[], stars: number): Promise<void> {
        await this.change(
            items.filter((item) => this.canMark(item)),
            { rating: stars },
        );
    }

    /** Adds the files among `items` to the favourites, or takes them out; says how many. */
    async setFavourite(items: LibraryItem[], favourite: boolean): Promise<void> {
        const files = items.filter((item) => this.canMark(item));
        if (!files.length) return;
        if (await this.change(files, { favourite }))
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
     * False when the key isn't one of them, or the file can't be marked.
     */
    runKey(event: KeyboardEvent, item: LibraryItem): boolean {
        if (!this.canMark(item)) return false;
        if (pressed(event, VIEWER_KEYS.favourite)) void this.toggleFavourite(item);
        else if (pressed(event, VIEWER_KEYS.rate) || pressed(event, VIEWER_KEYS.unrate))
            void this.change([item], { rating: Number(event.key) });
        else return false;
        return true;
    }

    /** Shows `change` on `items` at once, then saves it; back as it was (and a toast) when that fails. */
    private async change(items: LibraryItem[], change: { favourite?: boolean; rating?: number }): Promise<boolean> {
        const before = new Map(items.map((item) => [item.path, this.markOf(item)]));
        this.show(items.map((item) => ({ ...this.markOf(item), ...change, rating: this.ratingAfter(change, item) })));
        try {
            for (let start = 0; start < items.length; start += MAX_MARKED_AT_ONCE) {
                const paths = items.slice(start, start + MAX_MARKED_AT_ONCE).map((item) => item.path);
                this.show(await this.api.markFiles({ paths, ...change }));
            }
            return true;
        } catch (error) {
            this.show([...before.values()]);
            this.toasts.error(
                $localize`Could not save your favourites and ratings: ${(error as Error).message}:reason:`,
            );
            return false;
        }
    }

    /** The rating a change leaves: its own (0: none), else the one the item has. */
    private ratingAfter(change: { rating?: number }, item: LibraryItem): number | null {
        return (change.rating ?? this.stars(item)) || null;
    }

    private markOf(item: LibraryItem): FileMark {
        return { path: item.path, favourite: this.isFavourite(item), rating: this.stars(item) || null };
    }

    private show(marks: FileMark[]): void {
        this.changed.update((changed) => {
            const next = new Map(changed);
            for (const mark of marks) next.set(mark.path, mark);
            return next;
        });
    }
}

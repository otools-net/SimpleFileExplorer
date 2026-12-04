import { effect, Signal, untracked } from '@angular/core';
import { ToastService } from '../../core/feedback/toast.service';
import { LibraryItem } from '../../core/models/models';
import { quoted } from '../../files/file-dialog-texts';
import { ListingEdit } from '../library.models';
import { ListingStore } from '../listing.store';

/** What `ViewerFollow` reads of the viewer, and what it asks the viewer to do. */
export interface ViewerFollowHost {
    /** The path of the file shown; null when the viewer is closed. */
    path: Signal<string | null>;
    /** The file shown was renamed: show it again under its new path, from where it was. */
    renamed(item: LibraryItem): void;
    /** The file shown went: show this one in its place. */
    show(item: LibraryItem): void;
    close(): void;
}

/** Where the file shown was in the listing, while it was listed. */
interface Place {
    path: string;
    name: string;
    /** Its place among the files the viewer steps through; -1 when it isn't one of them (opened as text). */
    index: number;
    generation: number;
}

/**
 * Keeps the viewer on the file it shows when the listing changes under it. A rename made in this tab shows the file
 * again under its new name. A file that leaves the listing (deleted or moved, here or elsewhere) gives its place to
 * the next file the viewer steps through, else to the one before, else the viewer closes. When the change was made
 * elsewhere, a toast says so. Made by `ViewerComponent`.
 */
export class ViewerFollow {
    private place: Place | null = null;
    /** The last edit followed, or the one made before the viewer opened (not about the file shown now). */
    private handled: ListingEdit | null = null;
    private shown: string | null = null;

    constructor(
        private readonly store: ListingStore,
        private readonly toasts: ToastService,
        private readonly host: ViewerFollowHost,
    ) {
        effect(() => {
            const path = host.path();
            const edit = store.lastEdit();
            store.items();
            untracked(() => this.follow(path, edit));
        });
    }

    private follow(path: string | null, edit: ListingEdit | null): void {
        if (!this.shown) this.handled = edit;
        this.shown = path;
        if (!path) {
            this.place = null;
            return;
        }
        if (edit !== this.handled && edit?.kind === 'renamed' && edit.from === path) {
            this.handled = edit;
            this.place = null;
            this.host.renamed(edit.item);
            return;
        }
        const generation = this.store.generation();
        const listed = this.store.items().find((item) => item.path === path);
        if (listed) {
            const index = this.store.viewable().findIndex((item) => item.path === path);
            this.place = { path, name: listed.name, index, generation };
            return;
        }
        const place = this.place;
        if (!place || place.path !== path || place.generation !== generation) return;
        this.place = null;
        this.gone(place, edit);
    }

    /** The file shown left the listing: the next file in its place, else the one before; none, the viewer closes. */
    private gone(place: Place, edit: ListingEdit | null): void {
        const viewable = this.store.viewable();
        const next = place.index < 0 ? undefined : (viewable[place.index] ?? viewable[place.index - 1]);
        const here = edit?.kind === 'removed' && edit.paths.includes(place.path);
        if (!here)
            this.toasts.show(
                $localize`${quoted(place.name)}:name: is no longer in this folder. It was moved or deleted elsewhere.`,
            );
        if (next) this.host.show(next);
        else this.host.close();
    }
}

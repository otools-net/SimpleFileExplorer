import { Injectable, signal } from '@angular/core';
import { LibraryRoute } from '../library-route';

/**
 * The folder filter (folder-filter.md): a box that narrows the folder listed to the items whose name contains the
 * text typed, the server applying it before paging. It belongs to the folder it was opened in: listing another place
 * (another folder, a search, a collection, the timeline) closes it. Never in the address.
 */
@Injectable({ providedIn: 'root' })
export class FolderFilter {
    /** The box is shown. */
    readonly open = signal(false);
    /** The text the listing is asked with ('' for the whole folder); the box sets it once typing pauses. */
    readonly applied = signal('');
    /** The folder's number of items before it was filtered ("N of M items"); null when unknown. */
    readonly whole = signal<number | null>(null);
    /** Bumped to put the focus in the box again (the key pressed while it is open). */
    readonly focusRequests = signal(0);
    /** The place the filter was opened in (`placeOf`); null when closed. */
    private place: string | null = null;

    /** The box can be shown for `route`: a folder of the library or of a connection, not the timeline. */
    static filterable(route: LibraryRoute, timeline: boolean): boolean {
        return !route.q && !route.col && !timeline;
    }

    /** Opens the box for the folder of `route`, whose listing holds `total` items; focuses it when already open. */
    show(route: LibraryRoute, total: number | null): void {
        if (this.open() && this.place === placeOf(route)) {
            this.focusRequests.update((n) => n + 1);
            return;
        }
        this.place = placeOf(route);
        this.applied.set('');
        this.whole.set(total);
        this.open.set(true);
    }

    /** Closes the box; the caller lists the whole folder again when a text was applied. */
    close(): void {
        this.place = null;
        this.open.set(false);
        this.applied.set('');
        this.whole.set(null);
    }

    /**
     * The text the listing of `route` is asked with. Another place than the filter's closes it: the filter ends when
     * the user opens another folder or a search.
     */
    textFor(route: LibraryRoute, timeline: boolean): string {
        if (!this.open()) return '';
        if (this.place === placeOf(route) && FolderFilter.filterable(route, timeline)) return this.applied();
        this.close();
        return '';
    }
}

/** A folder of the library or of a connection, whatever its order. */
function placeOf(route: LibraryRoute): string {
    return `${route.c ?? ''}|${route.path}`;
}

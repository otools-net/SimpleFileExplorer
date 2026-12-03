import { signal } from '@angular/core';
import { LibraryItem } from '../core/models/models';

/**
 * The files and folders of the listing selected to be tagged, renamed... together, and the one a shift-click extends
 * a range from. `ListingStore` makes it and keeps it in step with its items.
 */
export class ListingSelection {
    /** Paths of the selected files and folders; cleared on navigation. */
    readonly paths = signal<ReadonlySet<string>>(new Set());
    /** Path of the file last (de)selected: shift-click extends from it. */
    private anchor: string | null = null;

    /** `items`: the items listed, in order. */
    constructor(private readonly items: () => LibraryItem[]) {}

    has(path: string): boolean {
        return this.paths().has(path);
    }

    /** Selects or deselects `item`; with `range`, every item listed between the anchor and this one too. */
    select(item: LibraryItem, selected: boolean, range: boolean): void {
        let items = [item];
        if (range && this.anchor && this.anchor !== item.path) {
            const listed = this.items();
            const from = listed.findIndex((entry) => entry.path === this.anchor);
            const to = listed.findIndex((entry) => entry.path === item.path);
            if (from >= 0 && to >= 0) items = listed.slice(Math.min(from, to), Math.max(from, to) + 1);
        }
        const selection = new Set(this.paths());
        for (const file of items) {
            if (selected) selection.add(file.path);
            else selection.delete(file.path);
        }
        this.anchor = item.path;
        this.paths.set(selection);
    }

    /** Every file and folder loaded. */
    selectAll(): void {
        this.paths.set(new Set(this.items().map((item) => item.path)));
    }

    /** Nothing selected; the same set kept when nothing was. */
    clear(): void {
        if (!this.paths().size) return;
        this.anchor = null;
        this.paths.set(new Set());
    }

    /** A new listing: nothing selected, no anchor. */
    reset(): void {
        this.paths.set(new Set());
        this.anchor = null;
    }

    /** The item `oldPath` is now at `newPath`: selected still if it was, the anchor still if it was. */
    renamed(oldPath: string, newPath: string): void {
        if (this.paths().has(oldPath)) {
            const selection = new Set(this.paths());
            selection.delete(oldPath);
            selection.add(newPath);
            this.paths.set(selection);
        }
        if (this.anchor === oldPath) this.anchor = newPath;
    }

    /** Items taken out of the listing: out of the selection too. */
    removed(gone: ReadonlySet<string>): void {
        if ([...this.paths()].some((path) => gone.has(path)))
            this.paths.set(new Set([...this.paths()].filter((path) => !gone.has(path))));
        if (this.anchor && gone.has(this.anchor)) this.anchor = null;
    }

    /** The listing loaded again: what is not in it any more is no longer selected. */
    keepOnly(listed: ReadonlyMap<string, unknown>): void {
        const selection = this.paths();
        if (selection.size && [...selection].some((path) => !listed.has(path)))
            this.paths.set(new Set([...selection].filter((path) => listed.has(path))));
    }
}

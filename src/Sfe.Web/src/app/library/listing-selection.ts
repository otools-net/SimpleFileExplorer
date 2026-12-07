import { signal } from '@angular/core';
import { LibraryItem } from '../core/models/models';
import type { ListingStacks } from './stacks/listing-stacks';

/**
 * The files and folders of the listing selected to be tagged, renamed... together, and the one a shift-click extends
 * a range from. `ListingStore` makes it and keeps it in step with its items. Selecting a stack selects all its files.
 */
export class ListingSelection {
    /** Paths of the selected files and folders; cleared on navigation. */
    readonly paths = signal<ReadonlySet<string>>(new Set());
    /** Path of the file last (de)selected: shift-click extends from it. */
    private anchor: string | null = null;

    /** `listing`: its items loaded, in order, and the stacks shown as one tile. */
    constructor(private readonly listing: { items: () => LibraryItem[]; readonly stacks: ListingStacks }) {}

    private items(): LibraryItem[] {
        return this.listing.items();
    }

    private stacks(): ListingStacks {
        return this.listing.stacks;
    }

    has(path: string): boolean {
        return this.paths().has(path);
    }

    /**
     * Selects or deselects `item`; with `range`, every item shown between the anchor and this one too; with all the
     * files of the stacks among them.
     */
    select(item: LibraryItem, selected: boolean, range: boolean): void {
        let items = [item];
        if (range && this.anchor && this.anchor !== item.path) {
            const listed = this.shown();
            const from = listed.findIndex((entry) => entry.path === this.anchor);
            const to = listed.findIndex((entry) => entry.path === item.path);
            if (from >= 0 && to >= 0) items = listed.slice(Math.min(from, to), Math.max(from, to) + 1);
        }
        const selection = new Set(this.paths());
        for (const file of this.stacks().withParts(items)) {
            if (selected) selection.add(file.path);
            else selection.delete(file.path);
        }
        this.anchor = item.path;
        this.paths.set(selection);
    }

    /** The items shown, in order: the folders, then the files with a stack once (its tile); what ranges run through. */
    shown(): LibraryItem[] {
        return [...this.items().filter((entry) => entry.kind === 'directory'), ...this.stacks().files()];
    }

    /**
     * The selection made by a gesture over several items at once (a rectangle drawn with the mouse, a finger sliding
     * over a run): `base`, with the items shown at `paths` added, or taken out when `selected` is false (a stack's tile
     * stands for all its files). `anchor`, when given, is where a shift-click extends from next.
     */
    paint(base: ReadonlySet<string>, paths: Iterable<string>, selected: boolean, anchor: string | null = null): void {
        const selection = new Set(base);
        for (const path of paths)
            for (const part of this.stacks().pathsOf(path)) {
                if (selected) selection.add(part);
                else selection.delete(part);
            }
        if (anchor) this.anchor = anchor;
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

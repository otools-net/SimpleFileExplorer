import { computed, Signal, signal } from '@angular/core';
import { readPreference, writePreference } from '../../core/browser/preferences';
import { LibraryItem } from '../../core/models/models';
import { findStacks, foldStacks, Stack, Stacks, withStackParts } from './stack-rules';

const STACKS_KEY = 'sfe.stacks';
const NONE: Stacks = new Map();

/** What `ListingStacks` reads of the listing (`ListingStore`). */
export interface StacksHost {
    /** The files loaded, in listing order. */
    files: Signal<LibraryItem[]>;
    /** Where stacks are never made: the timeline, the search in every place. */
    flat: () => boolean;
}

/**
 * The listing's pairs and stacks (picture-stacks.md): found among the files loaded, each shown as one tile unless
 * this browser turned them off (`sfe.stacks`). A selection, a move, a delete... of a stack acts on all its files.
 */
export class ListingStacks {
    /** This browser shows stacks (on unless turned off). */
    readonly on = signal(readPreference(STACKS_KEY) !== 'off');
    /** The stacks there would be among the files loaded, shown or not (the menu offers the switch when there are). */
    readonly found = computed(() => (this.host.flat() ? NONE : findStacks(this.host.files())));
    /** The stacks shown, by the path of each of their files. */
    readonly shown = computed(() => (this.on() ? this.found() : NONE));
    /** The files as the listing shows them: each stack once, by its cover. */
    readonly files = computed(() => foldStacks(this.host.files(), this.shown()));

    constructor(private readonly host: StacksHost) {}

    /** Shows the stacks, or every file apart; kept in this browser. */
    turn(on: boolean): void {
        this.on.set(on);
        writePreference(STACKS_KEY, on ? 'on' : 'off');
    }

    /** The stack shown that `path` is a file of; null when none. */
    of(path: string): Stack | null {
        return this.shown().get(path) ?? null;
    }

    /** A file of a stack that isn't its cover: the listing doesn't show it on its own. */
    hidden(path: string): boolean {
        const stack = this.of(path);
        return Boolean(stack && stack.cover.path !== path);
    }

    /** `items` with all the files of their stacks. */
    withParts(items: readonly LibraryItem[]): LibraryItem[] {
        return withStackParts(items, this.shown());
    }

    /** The paths of the files of the stack of `path`; just `path` when it is in none. */
    pathsOf(path: string): string[] {
        return this.of(path)?.parts.map((part) => part.path) ?? [path];
    }

    /** The path of the tile that shows `path`: its stack's cover, else itself. */
    tileOf(path: string): string {
        return this.of(path)?.cover.path ?? path;
    }
}

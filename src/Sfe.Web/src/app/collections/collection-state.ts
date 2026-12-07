import { computed, inject, Injectable, signal } from '@angular/core';
import { Api } from '../core/api/api.service';
import { ConfigService } from '../core/config.service';
import { Rights } from '../core/rights';
import type { ItemCommand } from '../files/commands/item-scope';
import { CollectionView } from './collection.models';

/**
 * What the page knows of collections (collections.md): the one listed (read by its heading), and those the account
 * sees (read by the sidebar and the Add to collection dialog). Small on purpose: it is in the first download, for the
 * item menu.
 */
@Injectable({ providedIn: 'root' })
export class CollectionState {
    private readonly api = inject(Api);
    private readonly config = inject(ConfigService);

    /** The collection listed, once its heading has read it; null elsewhere. */
    readonly current = signal<CollectionView | null>(null);
    /** The collections the account sees, its own first; null until read. */
    readonly list = signal<CollectionView[] | null>(null);
    /** The account may make collections: in the library (not a connection), with the right. */
    readonly canMake = computed(() => this.config.can(Rights.editCollections) && !this.config.place());
    /** The commands on the files of the account's own collection listed, once its heading has loaded them. */
    readonly editor = signal<CollectionEditing | null>(null);
    /** The account may change the collection listed: its own. */
    readonly editable = computed(() => this.canMake() && Boolean(this.current()?.mine));

    /** Reads the list again (after a change, or when the page is shown); kept as it was when that fails. */
    async reload(): Promise<void> {
        try {
            this.list.set(await this.api.collections());
        } catch {
            /* The sidebar keeps the list it had. */
        }
    }

    /** A collection changed: the heading and the list show it as it is now. */
    changed(view: CollectionView): void {
        if (this.current()?.id === view.id) this.current.set(view);
        this.list.update((list) => {
            if (!list) return list;
            const others = list.filter((c) => c.id !== view.id);
            return [...others, view].sort(byOwnThenName);
        });
    }

    /** A collection deleted: out of the list. */
    removed(id: number): void {
        if (this.current()?.id === id) this.current.set(null);
        this.list.update((list) => list && list.filter((c) => c.id !== id));
    }
}

/** What the editor of the collection listed offers (`CollectionEditor`, loaded with its heading). */
export interface CollectionEditing {
    commands: Record<'collectionUp' | 'collectionDown' | 'collectionCover' | 'collectionRemove', ItemCommand>;
    move(move: { paths: string[]; before: string | null }): Promise<void>;
}

/** The order of the list: the account's own first, then the others', each by name. */
export function byOwnThenName(a: CollectionView, b: CollectionView): number {
    if (a.mine !== b.mine) return a.mine ? -1 : 1;
    return a.name.localeCompare(b.name) || a.id - b.id;
}

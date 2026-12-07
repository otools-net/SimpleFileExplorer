import { inject, Injectable } from '@angular/core';
import { Rights } from '../core/rights';
import { ItemCommand, ItemCommandId, ItemMenuEntry, ItemScope, namesOf, refused } from '../files/commands/item-scope';
import { Dialogs } from '../library/dialogs.service';
import { ListingStore } from '../library/listing.store';
import { CollectionEditing, CollectionState } from './collection-state';

/**
 * The entries of collections for `ItemCommands` (collections.md): Add to collection… on files of the library; on the
 * files of the account's own collection listed, those of its editor (Move up, Move down, Use as cover, Remove from
 * collection), which comes with the collection's heading. Small: it is in the first download, for the item menu.
 */
@Injectable({ providedIn: 'root' })
export class CollectionCommands {
    private readonly store = inject(ListingStore);
    private readonly state = inject(CollectionState);
    private readonly dialogs = inject(Dialogs);

    readonly commands: Partial<Record<ItemCommandId, ItemCommand>> = {
        collection: (scope) => this.add(scope),
        collectionUp: (scope) => this.edit('collectionUp', scope),
        collectionDown: (scope) => this.edit('collectionDown', scope),
        collectionCover: (scope) => this.edit('collectionCover', scope),
        collectionRemove: (scope) => this.edit('collectionRemove', scope),
    };

    private edit(id: keyof CollectionEditingCommands, scope: ItemScope): ItemMenuEntry | null {
        return this.state.editor()?.commands[id](scope) ?? null;
    }

    private add(scope: ItemScope): ItemMenuEntry | null {
        const files = scope.targets.filter((target) => target.kind !== 'directory');
        if (!files.length || !this.state.canMake() || this.store.route().c || !this.dialogs.collection()) return null;
        const several = files.length > 1;
        const entry: ItemMenuEntry = {
            id: 'collection',
            label: $localize`Add to collection…`,
            icon: 'album',
            title: several
                ? $localize`Put the selected files into one of your collections, or into a new one.`
                : $localize`Put this file into one of your collections, or into a new one.`,
            run: () => this.dialogs.collection()?.add(files.map((file) => file.path)),
        };
        const allowed = files.every((file) => this.store.can(Rights.editCollections, file));
        return refused(entry, allowed, 'collection', namesOf(scope));
    }
}

type CollectionEditingCommands = CollectionEditing['commands'];

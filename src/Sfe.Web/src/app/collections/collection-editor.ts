import { computed, inject } from '@angular/core';
import { Api } from '../core/api/api.service';
import { ToastService } from '../core/feedback/toast.service';
import { LibraryItem } from '../core/models/models';
import { ItemMenuEntry, ItemScope } from '../files/commands/item-scope';
import { ListingStore } from '../library/listing.store';
import { CollectionMove, moveBlock, moveDown, moveUp } from './collection-order';
import { CollectionEditing, CollectionState } from './collection-state';

/**
 * The entries of the files of the account's own collection listed (collections.md): Move up, Move down, Use as cover
 * and Remove from collection, for `ItemCommands` through `CollectionCommands`; moving by dragging calls `move` too.
 * Made by the collection's heading (a chunk of its own), in its injection context.
 */
export class CollectionEditor implements CollectionEditing {
    private readonly api = inject(Api);
    private readonly store = inject(ListingStore);
    private readonly state = inject(CollectionState);
    private readonly toasts = inject(ToastService);

    readonly commands: CollectionEditing['commands'] = {
        collectionUp: (scope) => this.moveEntry(scope, 'up'),
        collectionDown: (scope) => this.moveEntry(scope, 'down'),
        collectionCover: (scope) => this.cover(scope),
        collectionRemove: (scope) => this.remove(scope),
    };

    /** The collection listed is the account's own: its files can be moved, taken out and made its cover. */
    private readonly editing = computed(() => (this.state.editable() ? this.state.current() : null));

    /** Moves the files at `paths` before `before` (null: to the end), here at once and then on the server. */
    async move({ paths, before }: CollectionMove): Promise<void> {
        const collection = this.editing();
        if (!collection || !paths.length || paths.includes(before ?? '')) return;
        const atEnd = before === null && this.store.hasMore();
        // Moved to the end while more files are to come: they show again when the last page is loaded.
        this.store.items.update((items) =>
            atEnd ? items.filter((item) => !paths.includes(item.path)) : moveBlock(items, paths, before),
        );
        try {
            await this.api.moveInCollection(collection.id, paths, before);
        } catch (error) {
            this.toasts.error(
                $localize`Could not change the order of the collection: ${(error as Error).message}:reason:`,
            );
            void this.store.load();
        }
    }

    private moveEntry(scope: ItemScope, direction: 'up' | 'down'): ItemMenuEntry | null {
        if (!this.editing()) return null;
        const paths = scope.targets.map((target) => target.path);
        const items = this.store.items();
        const move = direction === 'up' ? moveUp(items, paths) : moveDown(items, paths, this.store.hasMore());
        if (!move) return null;
        const several = scope.targets.length > 1;
        return {
            id: direction === 'up' ? 'collectionUp' : 'collectionDown',
            label: direction === 'up' ? $localize`Move up` : $localize`Move down`,
            icon: direction === 'up' ? 'up' : 'down',
            title: this.moveTitle(direction, several),
            run: () => void this.move(move),
        };
    }

    private moveTitle(direction: 'up' | 'down', several: boolean): string {
        if (direction === 'up')
            return several
                ? $localize`Move the selected files one place earlier in the collection.`
                : $localize`Move this file one place earlier in the collection.`;
        return several
            ? $localize`Move the selected files one place later in the collection.`
            : $localize`Move this file one place later in the collection.`;
    }

    private cover({ item, targets }: ItemScope): ItemMenuEntry | null {
        const collection = this.editing();
        if (!collection || targets.length > 1 || item.kind === 'directory') return null;
        if (collection.coverChosen && collection.cover === item.path) return null;
        return {
            id: 'collectionCover',
            label: $localize`Use as cover`,
            icon: 'image',
            title: $localize`Show this file for the collection, in place of its first file.`,
            run: () => void this.setCover(collection.id, item),
        };
    }

    private remove(scope: ItemScope): ItemMenuEntry | null {
        const collection = this.editing();
        if (!collection) return null;
        const paths = scope.targets.map((target) => target.path);
        return {
            id: 'collectionRemove',
            label: $localize`Remove from collection`,
            icon: 'close',
            title:
                paths.length > 1
                    ? $localize`Take the selected files out of this collection. They stay where they are in the \
library.`
                    : $localize`Take this file out of this collection. It stays where it is in the library.`,
            run: () => void this.takeOut(collection.id, paths),
        };
    }

    private async setCover(id: number, item: LibraryItem): Promise<void> {
        try {
            this.state.changed(await this.api.setCollectionCover(id, item.path));
            this.toasts.success($localize`“${item.name}:name:” is now the cover of the collection.`);
        } catch (error) {
            this.toasts.error($localize`Could not change the cover: ${(error as Error).message}:reason:`);
        }
    }

    private async takeOut(id: number, paths: string[]): Promise<void> {
        try {
            const view = await this.api.removeFromCollection(id, paths);
            this.store.applyRemoved(paths);
            this.state.changed(view);
        } catch (error) {
            this.toasts.error(
                $localize`Could not take the files out of the collection: ${(error as Error).message}:reason:`,
            );
        }
    }
}

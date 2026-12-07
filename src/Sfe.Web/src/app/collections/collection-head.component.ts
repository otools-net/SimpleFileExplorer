import { ChangeDetectionStrategy, Component, computed, DestroyRef, effect, inject, untracked } from '@angular/core';
import { Api } from '../core/api/api.service';
import { ConfigService } from '../core/config.service';
import { icu } from '../core/i18n/icu';
import { joinParts } from '../core/format';
import { ToastService } from '../core/feedback/toast.service';
import { Dialogs } from '../library/dialogs.service';
import { ListingStore } from '../library/listing.store';
import { ShareCommands } from '../sharing/share-commands';
import { IconComponent } from '../shared/icon.component';
import { CollectionDrags } from './collection-drags';
import { CollectionEditor } from './collection-editor';
import { CollectionState } from './collection-state';

/**
 * The heading of a collection listed (`?col=`, collections.md), in place of the folder's location: its cover, name,
 * count and who sees it; for its owner, Rename…, Share or Stop sharing, Share… (a public link, when the space allows
 * them) and Delete…. It reads the collection when the listing changes, and takes the drags that reorder its files
 * (`CollectionDrags`). A chunk of its own.
 */
@Component({
    selector: 'section[sfeCollectionHead]',
    imports: [IconComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: {
        class: 'location collection-head',
        '(document:dragover)': 'drags.over($event)',
        '(document:dragleave)': 'drags.leave($event)',
        '(document:drop)': 'drags.drop($event)',
        '(document:dragend)': 'drags.end()',
    },
    templateUrl: './collection-head.component.html',
})
export class CollectionHeadComponent {
    private readonly api = inject(Api);
    private readonly config = inject(ConfigService);
    private readonly toasts = inject(ToastService);
    private readonly dialogs = inject(Dialogs);
    protected readonly store = inject(ListingStore);
    protected readonly state = inject(CollectionState);
    protected readonly shares = inject(ShareCommands);
    protected readonly drags = new CollectionDrags();

    protected readonly collection = this.state.current;
    protected readonly cover = computed(() => {
        const cover = this.collection()?.cover;
        return cover ? this.config.libraryLinks.thumbnail(cover) : null;
    });
    protected readonly summary = computed(() => {
        const collection = this.collection();
        if (!collection) return '';
        const total = this.store.total()?.count ?? collection.count ?? 0;
        return joinParts([icu($localize`{count, plural, one {# file} other {# files}}`, { count: total }), this.who()]);
    });
    protected readonly shareTitle = computed(() =>
        this.collection()?.shared
            ? $localize`Stop sharing this collection: only you will see it.`
            : $localize`Share this collection with everyone in this space. Each person sees only the files that \
they may see.`,
    );

    constructor() {
        this.state.editor.set(new CollectionEditor());
        inject(DestroyRef).onDestroy(() => this.state.editor.set(null));
        effect(() => {
            const id = this.store.route().col;
            this.store.generation();
            untracked(() => void this.read(id ?? null));
        });
    }

    protected rename(): void {
        const collection = this.collection();
        if (collection) this.dialogs.collection()?.rename(collection);
    }

    /** Opens the share dialog on the collection: a public link that gives its files. */
    protected shareLink(): void {
        const collection = this.collection();
        if (collection) this.shares.open({ kind: 'collection', id: collection.id, name: collection.name });
    }

    protected remove(): void {
        const collection = this.collection();
        if (collection) this.dialogs.collection()?.delete(collection);
    }

    protected async toggleShared(): Promise<void> {
        const collection = this.collection();
        if (!collection) return;
        try {
            this.state.changed(await this.api.updateCollection(collection.id, { shared: !collection.shared }));
        } catch (error) {
            this.toasts.error($localize`Could not change the collection: ${(error as Error).message}:reason:`);
        }
    }

    /** Who sees the collection, in words. */
    private who(): string {
        const collection = this.collection();
        if (!collection) return '';
        if (!collection.mine)
            return collection.owner
                ? $localize`Shared by ${collection.owner}:name:`
                : $localize`Shared with everyone in this space`;
        return collection.shared ? $localize`Shared with everyone in this space` : $localize`Only you see it`;
    }

    private async read(id: number | null): Promise<void> {
        if (this.collection()?.id !== id) this.state.current.set(null);
        if (id === null) return;
        try {
            const view = await this.api.collection(id);
            if (this.store.route().col === id) this.state.current.set(view);
        } catch {
            /* The listing says why it can't be shown. */
        }
    }
}

import { computed, signal } from '@angular/core';
import { SharedItem } from './share.models';
import { ShareSession } from './share-session';
import { SharedApi } from './shared-api';

/** A folder on the way from the share's top to the folder shown (its `path` as the routes name it). */
export interface ShareCrumb {
    name: string;
    path: string;
}

/**
 * The folder of a share that the page lists, loaded a page (≤ 200) at a time as the guest scrolls: the shared
 * folder, a sub-folder (when the share shows them), the items of a share of items, or a collection's files (paged by
 * its cursor). The way back up is the folders
 * opened on the way down (`trail`): a path doesn't tell the names of an items share's folders.
 */
export class ShareFolder {
    readonly trail = signal<ShareCrumb[]>([]);
    readonly items = signal<SharedItem[]>([]);
    readonly total = signal(0);
    readonly loading = signal(false);
    readonly failed = signal(false);
    private next: number | null = null;
    /** A collection's next page: its cursor. */
    private after: string | null = null;
    /** Each listing started counts: an answer for an earlier one is dropped. */
    private generation = 0;

    readonly path = computed(() => this.trail().at(-1)?.path ?? '');
    readonly folders = computed(() => this.items().filter((item) => item.kind === 'directory'));
    readonly files = computed(() => this.items().filter((item) => item.kind !== 'directory'));
    readonly hasMore = signal(false);

    constructor(
        private readonly api: SharedApi,
        private readonly session: ShareSession,
    ) {}

    /** Lists the share's top. */
    openTop(): Promise<void> {
        return this.list([]);
    }

    /** Lists a folder of the folder shown. */
    openFolder(folder: SharedItem): Promise<void> {
        return this.list([...this.trail(), { name: folder.name, path: folder.path }]);
    }

    /** Lists the folder of a crumb (`index` -1: the share's top). */
    openCrumb(index: number): Promise<void> {
        return this.list(this.trail().slice(0, index + 1));
    }

    /** The next page of the folder shown, if it has one and none is loading. */
    async loadMore(): Promise<void> {
        if ((this.next === null && this.after === null) || this.loading()) return;
        await this.load(this.generation, this.next ?? 0, this.after ?? undefined);
    }

    private async list(trail: ShareCrumb[]): Promise<void> {
        const generation = ++this.generation;
        this.trail.set(trail);
        this.items.set([]);
        this.total.set(0);
        this.next = null;
        this.after = null;
        this.hasMore.set(false);
        await this.load(generation, 0);
    }

    private async load(generation: number, from: number, after?: string): Promise<void> {
        this.loading.set(true);
        this.failed.set(false);
        try {
            const page = await this.session.call((id) => this.api.items(id, this.path(), from, after));
            if (generation !== this.generation) return;
            this.items.update((items) => [...items, ...page.items]);
            this.total.set(page.total);
            this.next = page.next;
            this.after = page.after ?? null;
            this.hasMore.set(page.next !== null || this.after !== null);
        } catch {
            if (generation === this.generation) this.failed.set(true);
        } finally {
            if (generation === this.generation) this.loading.set(false);
        }
    }
}

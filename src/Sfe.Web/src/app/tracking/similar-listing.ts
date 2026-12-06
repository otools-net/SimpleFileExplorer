import { computed, DestroyRef, Directive, inject, input, output, signal } from '@angular/core';
import { readPreference, writePreference } from '../core/browser/preferences';
import { ToastService } from '../core/feedback/toast.service';
import { whileBusy } from '../shared/busy.directive';
import { checkedOf } from '../shared/events';
import { SimilarVideoResults } from './tracking.models';

const POLL_MS = 1000;

/** What both comparisons answer: their status, and pages of groups cut from the last one. */
export interface SimilarAnswer<G> {
    status: SimilarVideoResults['status'];
    summary: { groups: number } | null;
    groups: G[];
    hasMore: boolean;
    next: string | null;
}

/**
 * The groups of a comparison that runs on the server in the background (similar videos, similar pictures): the first
 * page and the next ones, the status polled while the comparison runs and the panel `isOpen()`, "Compare now", and
 * "only in this folder" remembered per browser under `scopeKey()`.
 */
@Directive()
export abstract class SimilarListing<G, R extends SimilarAnswer<G>> {
    private readonly toasts = inject(ToastService);

    readonly folder = input('');
    readonly isOpen = input(false);
    readonly openFolder = output<string>();

    protected readonly checkedOf = checkedOf;
    protected readonly folderOnly = signal(false);
    protected readonly groups = signal<G[]>([]);
    protected readonly hasMore = signal(false);
    protected readonly loading = signal(false);
    protected readonly loadingMore = signal(false);
    protected readonly comparing = signal(false);
    protected readonly result = signal<R | null>(null);
    protected readonly failure = signal<string | null>(null);
    private next: string | null = null;
    private generation = 0;
    private poll = 0;

    protected readonly running = computed(() => this.result()?.status.state === 'running');
    /** For the tab. */
    readonly badge = computed(() => {
        const groups = this.result()?.summary?.groups;
        return groups ? groups.toLocaleString() : '';
    });

    constructor() {
        this.folderOnly.set(readPreference(this.scopeKey()) === '1');
        inject(DestroyRef).onDestroy(() => clearTimeout(this.poll));
    }

    /** The browser preference keeping "only in this folder". */
    protected abstract scopeKey(): string;

    /** The message when the next page can't be read. */
    protected abstract loadMoreFailed(reason: string): string;

    /** The message when a comparison can't be started. */
    protected abstract compareFailed(reason: string): string;

    /** A page of the last comparison's groups. */
    protected abstract fetch(query: { path: string; after: string | null }): Promise<R>;

    /** Starts a comparison on the server. */
    protected abstract start(): Promise<unknown>;

    /** `quiet`: a poll during a comparison; the list is only drawn again once the comparison is over. */
    async load({ append = false, quiet = false } = {}): Promise<void> {
        clearTimeout(this.poll);
        const current = append ? this.generation : ++this.generation;
        if (!append && !quiet) {
            this.groups.set([]);
            this.hasMore.set(false);
            this.loading.set(true);
            this.next = null;
        }
        try {
            const result = await this.fetch({
                path: this.folderOnly() ? this.folder() : '',
                after: append ? this.next : null,
            });
            if (current !== this.generation) return;
            this.show(result, { append, quiet });
        } catch (error) {
            if (current !== this.generation) return;
            if (append) {
                // The page of an older comparison: start over with the new one.
                this.toasts.error(this.loadMoreFailed((error as Error).message));
                void this.load();
                return;
            }
            this.groups.set([]);
            this.failure.set((error as Error).message);
        } finally {
            if (current === this.generation) this.loading.set(false);
        }
    }

    private show(result: R, { append, quiet }: { append: boolean; quiet: boolean }): void {
        const running = result.status.state === 'running';
        if (running && this.isOpen()) this.poll = setTimeout(() => this.load({ quiet: true }), POLL_MS);
        if (append) {
            this.groups.update((groups) => [...groups, ...result.groups]);
        } else {
            this.result.set(result);
            this.failure.set(null);
            if (quiet && running) return;
            this.groups.set(result.groups);
        }
        this.next = result.next;
        this.hasMore.set(result.hasMore);
    }

    protected more(): void {
        void whileBusy(this.loadingMore, () => this.load({ append: true }));
    }

    protected async compare(): Promise<void> {
        try {
            await whileBusy(this.comparing, () => this.start());
        } catch (error) {
            this.toasts.error(this.compareFailed((error as Error).message));
        }
        void this.load({ quiet: true });
    }

    protected setFolderOnly(only: boolean): void {
        this.folderOnly.set(only);
        writePreference(this.scopeKey(), only ? '1' : '0');
        void this.load();
    }
}

import { computed, signal } from '@angular/core';
import { ApiError } from '../core/api/api-error';
import { isRefusedChunk, readChunk } from '../files/uploads/chunk-digest';
import { ShareSession } from './share-session';
import { dropTexts } from './share-drop-texts';
import { SharedApi } from './shared-api';

/** Where a file sent through a drop link is. */
export type DropState = 'queued' | 'sending' | 'done' | 'failed' | 'cancelled';

/** A file a guest sends through a drop link. */
export interface DropItem {
    readonly key: number;
    readonly file: File;
    readonly name: string;
    readonly size: number;
    sent: number;
    state: DropState;
    /** Why it failed, in words for the guest. */
    message: string | null;
    /** The upload on the server, once started. */
    id: string | null;
}

/** Bytes per chunk, as the app's uploads (`files/uploads/uploads.ts`). */
export const DROP_CHUNK_BYTES = 8 * 1024 * 1024;
/** The smallest chunk tried when a proxy refuses large requests (413). */
const MIN_CHUNK_BYTES = 256 * 1024;
/** Files sent at once. */
const PARALLEL = 2;
/** Tries of a request before the file is marked failed (with Try again), waiting longer each time. */
const TRIES = 5;
const RETRY_DELAY = 1000;

/**
 * The files that a guest sends through a drop link (agents/docs/features/file-drop.md): picked or dropped, each sent
 * by its name alone (folders are not kept), two at a time, in chunks the server checks, with cancel and try again.
 * Only the guests' routes are called, through the session (a pass that ended is renewed once).
 */
export class ShareDrop {
    readonly items = signal<DropItem[]>([]);
    /** Files waiting or being sent. */
    readonly busy = computed(() => this.items().some((i) => i.state === 'queued' || i.state === 'sending'));
    readonly doneCount = computed(() => this.items().filter((i) => i.state === 'done').length);

    private next = 1;
    private running = 0;
    private chunkBytes = DROP_CHUNK_BYTES;
    private readonly aborts = new Map<number, AbortController>();

    constructor(
        private readonly api: SharedApi,
        private readonly session: ShareSession,
        private readonly wait: (ms: number) => Promise<void> = delay,
    ) {}

    /** Adds files to send; a file larger than the link takes fails at once, with why. */
    add(files: readonly File[]): void {
        const max = this.session.share()?.maxFileBytes ?? null;
        const added = files.map((file): DropItem => {
            const tooLarge = max !== null && file.size > max;
            return {
                key: this.next++,
                file,
                name: file.name,
                size: file.size,
                sent: 0,
                state: tooLarge ? 'failed' : 'queued',
                message: tooLarge ? dropTexts.tooLarge(file.name, max) : null,
                id: null,
            };
        });
        this.items.update((items) => [...items, ...added]);
        this.pump();
    }

    /** Stops sending a file; what the server received is removed. */
    cancel(item: DropItem): void {
        if (item.state !== 'queued' && item.state !== 'sending') return;
        item.state = 'cancelled';
        this.aborts.get(item.key)?.abort();
        if (item.id) void this.session.call((id) => this.api.cancelUpload(id, item.id as string)).catch(() => {});
        this.touch();
    }

    /** Sends a failed file again, from the start. */
    retry(item: DropItem): void {
        if (item.state !== 'failed' && item.state !== 'cancelled') return;
        Object.assign(item, { state: 'queued', message: null, id: null, sent: 0 });
        this.touch();
        this.pump();
    }

    /** Removes the files that are done, failed or cancelled from the list. */
    clearFinished(): void {
        this.items.update((items) => items.filter((i) => i.state === 'queued' || i.state === 'sending'));
    }

    private pump(): void {
        while (this.running < PARALLEL) {
            const item = this.items().find((i) => i.state === 'queued');
            if (!item) return;
            this.running++;
            item.state = 'sending';
            this.touch();
            void this.send(item).finally(() => {
                this.running--;
                this.pump();
            });
        }
    }

    private async send(item: DropItem): Promise<void> {
        try {
            if (!item.id) {
                const started = await this.attempt(item, (id) =>
                    this.api.startUpload(id, item.name, item.size, item.file.lastModified || null),
                );
                item.id = started.id;
            }
            while (item.state === 'sending' && item.sent < item.size) await this.sendChunk(item, item.id);
            if (item.state !== 'sending') return;
            await this.attempt(item, (id) => this.api.finishUpload(id, item.id as string));
            item.state = 'done';
        } catch (error) {
            if (item.state === 'sending') {
                item.state = 'failed';
                item.message = failure(error);
            }
        } finally {
            this.touch();
        }
    }

    private async sendChunk(item: DropItem, upload: string): Promise<void> {
        const abort = new AbortController();
        this.aborts.set(item.key, abort);
        try {
            const chunk = await readChunk(item.file, item.sent, this.chunkBytes);
            const answer = await this.attempt(
                item,
                (id) => this.api.sendChunk(id, upload, item.sent, chunk, abort.signal),
                (error) => this.proxyRefused(error),
            );
            item.sent = answer.received;
            this.touch();
        } finally {
            this.aborts.delete(item.key);
        }
    }

    /**
     * A request of the link, tried again after a wait when it failed on the way (or the server is busy); refused
     * requests (400, 409, 413, 507, a link gone) throw at once.
     */
    private async attempt<T>(
        item: DropItem,
        request: (id: number) => Promise<T>,
        smaller: (error: unknown) => boolean = () => false,
    ): Promise<T> {
        for (let tries = 1; ; tries++) {
            try {
                return await this.session.call(request);
            } catch (error) {
                if (item.state !== 'sending') throw error;
                if (smaller(error)) continue;
                if (tries >= TRIES || !mayRetry(error)) throw error;
                await this.wait(RETRY_DELAY * 2 ** (tries - 1));
            }
        }
    }

    /** A proxy in front of the server refused a chunk as too large: smaller chunks from now on. */
    private proxyRefused(error: unknown): boolean {
        if (!(error instanceof ApiError) || error.status !== 413 || this.chunkBytes <= MIN_CHUNK_BYTES) return false;
        this.chunkBytes = Math.max(MIN_CHUNK_BYTES, this.chunkBytes / 2);
        return true;
    }

    private touch(): void {
        this.items.update((items) => [...items]);
    }
}

/** Worth trying again: lost on the way, the server busy or briefly failing, a chunk damaged on the way. */
function mayRetry(error: unknown): boolean {
    if (!(error instanceof ApiError)) return true;
    if (error.status === 400) return !isRefusedChunk(error);
    return error.status === 0 || error.status === 429 || (error.status >= 500 && error.status !== 507);
}

/** Why a file failed, for the guest: the server's sentence when it gave one. */
function failure(error: unknown): string {
    if (error instanceof ApiError && error.status === 404) return dropTexts.linkGone();
    if (error instanceof ApiError && error.status !== 0 && error.status < 500) return error.message;
    if (error instanceof ApiError && error.status === 507) return error.message;
    return dropTexts.notSent();
}

function delay(ms: number): Promise<void> {
    return new Promise((resolve) => setTimeout(resolve, ms));
}

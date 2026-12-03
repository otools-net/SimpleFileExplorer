import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { Api, ApiError } from '../../core/api/api.service';
import { ConfigService } from '../../core/config.service';
import { isFileConflict, LibraryItem } from '../../core/models/models';
import { ConflictChoice } from '../file.models';
import { baseName } from '../../core/paths';
import { Rights } from '../../core/rights';
import { UsableConnections } from '../../core/usable-connections';
import { ToastService } from '../../core/feedback/toast.service';
import { isRefusedChunk, readChunk } from './chunk-digest';
import { currentPosition } from '../../library/items/listing-position';
import { ListingStore } from '../../library/listing.store';
import { showsTarget, uploadConnection } from './upload-places';
import { quoted } from '../file-dialog-texts';
import { notSaved, tooLargeToast, uploadedToast } from './upload-texts';
import { PickedFile, UploadBatch, UploadItem, UploadState } from './upload.models';
import { findInterrupted, UploadParts } from './upload-parts';

/** Bytes per chunk: well under the server's 16 MB and the usual proxy limits once raised from their defaults. */
export const CHUNK_BYTES = 8 * 1024 * 1024;
/** The smallest chunk tried when a proxy refuses large requests (413). */
const MIN_CHUNK_BYTES = 256 * 1024;
/** Files sent at once. */
const PARALLEL = 2;
/** Tries of a chunk before the file is marked failed (with Retry), waiting longer each time. */
const TRIES = 5;
const RETRY_DELAY = 1000;
/** Names asked about in one check (the server's limit). */
const CHECK_BATCH = 1000;

/**
 * Uploads (agents/docs/features/uploads.md): files and folders picked or dropped from the computer are checked for
 * names taken (asked once, with "the same for the rest"), started on the server and sent in chunks, two files at a
 * time, with pause, retry and cancel. An upload cut off by a reload is listed again from the server ("interrupted"):
 * picking or dropping the same file (name, size, date) goes on where it stopped.
 */
@Injectable({ providedIn: 'root' })
export class UploadQueue {
    private readonly api = inject(Api);
    private readonly config = inject(ConfigService);
    private readonly connections = inject(UsableConnections);
    private readonly store = inject(ListingStore);
    private readonly toasts = inject(ToastService);

    /** The batches shown in the operations panel, newest first. */
    readonly batches = signal<UploadBatch[]>([]);

    private readonly made = new UploadParts();
    /** Halved when a proxy in front of the server refuses a chunk as too large, for the rest of the page's uploads. */
    private chunkBytes = CHUNK_BYTES;
    private running = 0;
    private readonly aborts = new Map<number, AbortController>();
    private resumed = false;

    constructor() {
        const warn = (event: BeforeUnloadEvent) => {
            if (this.busy()) {
                event.preventDefault();
                event.returnValue = '';
            }
        };
        window.addEventListener('beforeunload', warn);
        inject(DestroyRef).onDestroy(() => window.removeEventListener('beforeunload', warn));
    }

    /** The session may upload into the folder listed (`folder` of it, when given). */
    canUploadInto(folder?: LibraryItem | null): boolean {
        if (!this.config.can(Rights.uploadFiles)) return false;
        if (folder) return this.store.can(Rights.uploadFiles, folder);
        return !this.store.searching() && !this.store.folderAccess()?.pathOnly && this.store.can(Rights.uploadFiles);
    }

    /** Files are being sent or wait: leaving the page would stop them. */
    busy(): boolean {
        return this.batches().some((batch) =>
            batch.items.some((item) => ['asking', 'queued', 'uploading'].includes(item.state)),
        );
    }

    /**
     * Lists the uploads a reload interrupted, once per page: the library's, and those into each connection the session
     * may write in.
     */
    async resume(): Promise<void> {
        if (this.resumed || !this.config.can(Rights.uploadFiles)) return;
        this.resumed = true;
        const writable = (await this.connections.load()).filter((connection) => connection.access === 'write');
        const places = [null, ...writable.map((connection) => connection.id)];
        const lists = await Promise.all(places.map((place) => this.api.uploads(false, place).catch(() => [])));
        const batches = places.flatMap((place, i) => this.made.interruptedBatches(lists[i], place));
        if (batches.length) this.batches.update((list) => [...list, ...batches]);
    }

    /** Uploads `files` into the folder `target` of `connection` (the library's: null): names taken are asked first. */
    async add(files: PickedFile[], target: string, connection = uploadConnection(this.config)): Promise<void> {
        if (!files.length) return;
        const fresh = this.queueOrResume(this.withoutTooLarge(files), target, connection);
        if (fresh.length && !(await this.checkNames(fresh, target, connection))) return;
        this.changed();
        this.pump();
    }

    /** The item a batch asks about now (the first name taken not answered yet). */
    question(batch: UploadBatch): UploadItem | null {
        return batch.items.find((item) => item.state === 'asking') ?? null;
    }

    /** Answers the question about `item`'s name; `forAll`: the same for the other names taken in its batch. */
    answer(batch: UploadBatch, item: UploadItem, choice: Exclude<ConflictChoice, 'ask'>, forAll: boolean): void {
        for (const asked of forAll ? batch.items.filter((i) => i.state === 'asking') : [item]) {
            asked.choice = choice;
            if (choice === 'skip' && !asked.id) asked.state = 'skipped';
            else asked.state = 'queued';
        }
        this.changed();
        this.pump();
    }

    pause(item: UploadItem): void {
        if (item.state === 'queued' || item.state === 'uploading') {
            item.state = 'paused';
            this.aborts.get(item.key)?.abort();
            this.changed();
        }
    }

    resumeItem(item: UploadItem): void {
        if (item.state === 'paused' || item.state === 'failed') {
            item.state = 'queued';
            item.tries = 0;
            item.message = null;
            this.changed();
            this.pump();
        }
    }

    pauseAll(batch: UploadBatch): void {
        batch.items.forEach((item) => this.pause(item));
    }

    resumeAll(batch: UploadBatch): void {
        batch.items.forEach((item) => this.resumeItem(item));
    }

    async cancel(item: UploadItem): Promise<void> {
        if (['done', 'skipped', 'cancelled'].includes(item.state)) return;
        item.state = 'cancelled';
        this.aborts.get(item.key)?.abort();
        this.changed();
        if (item.id) {
            try {
                await this.api.cancelUpload(item.id, this.batches().find((b) => b.items.includes(item))?.connection);
            } catch {
                // Gone already: nothing to remove.
            }
        }
    }

    async cancelAll(batch: UploadBatch): Promise<void> {
        await Promise.all(batch.items.map((item) => this.cancel(item)));
    }

    /** Closes a batch in the panel (its unfinished uploads are cancelled). */
    async dismiss(batch: UploadBatch): Promise<void> {
        await this.cancelAll(batch);
        this.batches.update((list) => list.filter((b) => b !== batch));
    }

    /** The files the space allows; a toast names those left out. */
    private withoutTooLarge(files: PickedFile[]): PickedFile[] {
        const max = (this.config.config()?.files?.maxUploadMegabytes ?? 0) * 1024 * 1024;
        const tooLarge = max ? files.filter((picked) => picked.file.size > max) : [];
        if (!tooLarge.length) return files;
        const names = tooLarge.map((picked) => picked.name);
        this.toasts.error(tooLargeToast(names, max / 1024 / 1024), 8000);
        return files.filter((picked) => !tooLarge.includes(picked));
    }

    /** The same file as an interrupted upload into that folder goes on there; the others are new items. */
    private queueOrResume(files: PickedFile[], target: string, connection: number | null): UploadItem[] {
        const fresh: UploadItem[] = [];
        for (const picked of files) {
            const interrupted = findInterrupted(this.batches(), target, connection, picked);
            if (!interrupted) {
                fresh.push(
                    this.made.item(picked.file, picked.name, picked.file.size, picked.file.lastModified || null),
                );
                continue;
            }
            interrupted.file = picked.file;
            interrupted.state = 'queued';
            interrupted.message = null;
        }
        return fresh;
    }

    /**
     * A new batch of `fresh`, its names checked: those taken are asked about first. False when the check failed (the
     * files are marked failed).
     */
    private async checkNames(fresh: UploadItem[], target: string, connection: number | null): Promise<boolean> {
        const batch = this.made.batch(target, fresh, connection);
        this.batches.update((list) => [batch, ...list]);
        try {
            await this.markTaken(batch, target, connection);
        } catch (error) {
            for (const item of fresh) this.fail(item, (error as Error).message);
            this.changed();
            return false;
        }
        for (const item of fresh) item.state = item.exists ? 'asking' : 'queued';
        return true;
    }

    /** Asks the server which names of `batch` are taken, `CHECK_BATCH` at a time. */
    private async markTaken(batch: UploadBatch, target: string, connection: number | null): Promise<void> {
        for (let i = 0; i < batch.items.length; i += CHECK_BATCH) {
            const part = batch.items.slice(i, i + CHECK_BATCH);
            const names = part.map((item) => item.name);
            const check = await this.api.checkUploads(target, names, connection);
            batch.canReplace = check.canReplace;
            const taken = new Set(check.existing);
            for (const item of part) item.exists = taken.has(item.name);
        }
    }

    /** Sends the queued files, `PARALLEL` at a time. */
    private pump(): void {
        while (this.running < PARALLEL) {
            const next = this.next();
            if (!next) return;
            this.running++;
            next.item.state = 'uploading';
            void this.upload(next.batch, next.item).finally(() => {
                this.running--;
                this.pump();
            });
        }
    }

    private next(): { batch: UploadBatch; item: UploadItem } | null {
        // Oldest batch first: the files of one folder go up together.
        for (const batch of [...this.batches()].reverse()) {
            const item = batch.items.find((i) => i.state === 'queued' && i.file);
            if (item) return { batch, item };
        }
        return null;
    }

    private async upload(batch: UploadBatch, item: UploadItem): Promise<void> {
        try {
            if (!item.id) {
                const modified = item.modified ? new Date(item.modified).toISOString() : null;
                const start = { target: batch.target, name: item.name, size: item.size, modified };
                item.id = (await this.api.startUpload(start, batch.connection)).id;
            }
            const id = item.id;
            while (item.sent < item.size && item.state === 'uploading') {
                const before = item.sent;
                const step = await this.sendChunk(batch, item, id);
                if (step === 'stop') return;
                if (step === 'restart') return this.upload(batch, item);
                if (step === 'smaller') continue;
                batch.sentHere += Math.max(0, item.sent - before);
                this.changed();
            }
            if ((item.state as UploadState) !== 'uploading') return;
            await this.finish(batch, item, id);
        } catch (error) {
            if ((item.state as UploadState) === 'uploading') this.fail(item, (error as Error).message);
        } finally {
            this.changed();
        }
    }

    /**
     * Sends the next chunk of `item` (upload `id`): `next` once sent, or after a failed try and its wait; `smaller`
     * when a proxy refused its size; `restart` when the server lost the upload; `stop` when the item was paused or
     * cancelled meanwhile. Throws after the last try, or for a chunk the server refuses.
     */
    private async sendChunk(batch: UploadBatch, item: UploadItem, id: string): Promise<ChunkStep> {
        // `next` picks only items with their file.
        if (!item.file) return 'stop';
        const abort = new AbortController();
        this.aborts.set(item.key, abort);
        try {
            const chunk = await readChunk(item.file, item.sent, this.chunkBytes);
            const upload = await this.api.sendUploadChunk(id, item.sent, chunk, abort.signal, batch.connection);
            item.sent = upload.received;
            item.tries = 0;
            return 'next';
        } catch (error) {
            return await this.chunkFailed(item, error);
        } finally {
            this.aborts.delete(item.key);
        }
    }

    private async chunkFailed(item: UploadItem, error: unknown): Promise<ChunkStep> {
        if ((item.state as UploadState) !== 'uploading') return 'stop';
        if (error instanceof ApiError && error.status === 404) {
            // Removed meanwhile (cancelled elsewhere, kept too long): start again.
            item.id = null;
            item.sent = 0;
            return 'restart';
        }
        if (error instanceof ApiError && error.status === 413 && this.chunkBytes > MIN_CHUNK_BYTES) {
            this.chunkBytes = Math.max(MIN_CHUNK_BYTES, this.chunkBytes / 2);
            return 'smaller';
        }
        if (++item.tries >= TRIES || isRefusedChunk(error)) throw error;
        await delay(RETRY_DELAY * 2 ** (item.tries - 1));
        return 'next';
    }

    private async finish(batch: UploadBatch, item: UploadItem, id: string): Promise<void> {
        const result = await this.api.finishUpload(id, item.choice, batch.connection);
        if (result === null) {
            item.state = 'skipped';
        } else if (isFileConflict(result)) {
            if (result.type === 'file-exists') {
                // Taken since the check: asked now.
                item.exists = true;
                item.state = 'asking';
            } else {
                this.fail(item, result.detail ?? notSaved());
            }
        } else {
            item.state = 'done';
            this.added(batch, item, result);
        }
        this.ended(batch);
    }

    /** The listing shows a file uploaded into the folder listed (the first folder of a folder upload). */
    private added(batch: UploadBatch, item: UploadItem, file: LibraryItem): void {
        if (showsTarget(this.store.route(), batch.target, batch.connection) && !item.name.includes('/'))
            this.store.applyAdded(file);
    }

    /** A batch whose files are all done: the listing is loaded again for its new folders, a toast says it. */
    private ended(batch: UploadBatch): void {
        if (batch.items.some((item) => ['asking', 'queued', 'uploading', 'paused'].includes(item.state))) return;
        const done = batch.items.filter((item) => item.state === 'done');
        const shown = showsTarget(this.store.route(), batch.target, batch.connection);
        if (done.some((item) => item.name.includes('/')) && shown)
            void this.store.load({ ...currentPosition(), loaded: this.store.items().length + 1 });
        if (done.length)
            this.toasts.success(
                uploadedToast(done.length, quoted(baseName(batch.target) || this.config.libraryName())),
            );
    }

    private fail(item: UploadItem, message: string): void {
        item.state = 'failed';
        item.message = message;
    }

    /** The objects changed in place: a new list, for the panel. */
    private changed(): void {
        this.batches.update((list) => [...list]);
    }
}

/** What the sending loop does after a chunk (UploadQueue.sendChunk). */
type ChunkStep = 'next' | 'smaller' | 'restart' | 'stop';

function delay(ms: number): Promise<void> {
    return new Promise((resolve) => setTimeout(resolve, ms));
}

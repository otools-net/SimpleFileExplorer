import { UploadInfo } from '../file.models';
import { PickedFile, UploadBatch, UploadItem } from './upload.models';

/** The items and batches of UploadQueue, each with a key of its own (for tracking in the panel). */
export class UploadParts {
    private nextKey = 0;

    /** Batches of the uploads into `connection` (the library: null) a reload cut off, one per folder. */
    interruptedBatches(unfinished: UploadInfo[], connection: number | null): UploadBatch[] {
        const byTarget = new Map<string, UploadInfo[]>();
        for (const upload of unfinished) byTarget.set(upload.target, [...(byTarget.get(upload.target) ?? []), upload]);
        return [...byTarget].map(([target, uploads]) =>
            this.batch(
                target,
                uploads.map((upload) => ({
                    ...this.item(null, upload.name, upload.size, upload.modified ? Date.parse(upload.modified) : null),
                    id: upload.id,
                    sent: upload.received,
                    state: 'interrupted' as const,
                })),
                connection,
            ),
        );
    }

    /** A new item, queued. */
    item(file: File | null, name: string, size: number, modified: number | null): UploadItem {
        return {
            key: ++this.nextKey,
            file,
            name,
            size,
            modified,
            id: null,
            sent: 0,
            state: 'queued',
            exists: false,
            choice: 'ask',
            message: null,
            tries: 0,
        };
    }

    /** A new batch of `items` into `target`, started now. */
    batch(target: string, items: UploadItem[], connection: number | null = null): UploadBatch {
        return { key: ++this.nextKey, target, connection, items, canReplace: false, started: Date.now(), sentHere: 0 };
    }
}

/** The interrupted upload of `picked` into that folder, if any: same name and size, about the same date. */
export function findInterrupted(
    batches: readonly UploadBatch[],
    target: string,
    connection: number | null,
    picked: PickedFile,
): UploadItem | null {
    for (const batch of batches) {
        if (batch.target !== target || batch.connection !== connection) continue;
        const match = batch.items.find(
            (item) =>
                item.state === 'interrupted' &&
                item.name === picked.name &&
                item.size === picked.file.size &&
                (item.modified === null ||
                    !picked.file.lastModified ||
                    Math.abs(item.modified - picked.file.lastModified) < 2000),
        );
        if (match) return match;
    }
    return null;
}

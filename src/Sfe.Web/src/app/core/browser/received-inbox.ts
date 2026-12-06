import type { PickedFile } from '../../files/uploads/upload.models';

/**
 * Files shared to SFE from another app (Android's share sheet: the manifest's `share_target`). The service worker
 * (sw.ts, `receiveShare`) keeps them in this cache of the browser, one answer per file, until the page `received`
 * uploads them or the person discards them; signing out forgets them too (agents/docs/features/pwa.md).
 */
export const RECEIVED_CACHE = 'sfe-share-inbox';

/** The headers the worker writes beside each file's bytes: its name (URI-encoded) and its date. */
export const RECEIVED_NAME = 'X-Sfe-Name';
export const RECEIVED_MODIFIED = 'X-Sfe-Modified';

function cacheStorage(): CacheStorage | null {
    return typeof caches === 'undefined' ? null : caches;
}

/** The files waiting, in the order they were shared. */
export async function readReceived(storage = cacheStorage()): Promise<PickedFile[]> {
    if (!storage || !(await storage.has(RECEIVED_CACHE))) return [];
    const cache = await storage.open(RECEIVED_CACHE);
    const keys = [...(await cache.keys())].sort((a, b) => order(a.url) - order(b.url));
    const files: PickedFile[] = [];
    for (const key of keys) {
        const answer = await cache.match(key);
        if (!answer) continue;
        const blob = await answer.blob();
        const name = decodeURIComponent(answer.headers.get(RECEIVED_NAME) ?? '') || 'shared file';
        const lastModified = Number(answer.headers.get(RECEIVED_MODIFIED)) || Date.now();
        files.push({ file: new File([blob], name, { type: blob.type, lastModified }), name });
    }
    return files;
}

/** Forgets the files waiting (uploaded, discarded, or the session ended). */
export async function forgetReceived(storage = cacheStorage()): Promise<void> {
    await storage?.delete(RECEIVED_CACHE).catch(() => false);
}

/** A file's place in the share: the number ending its key (`share-inbox/3`). */
function order(url: string): number {
    return Number(url.split('/').pop()) || 0;
}

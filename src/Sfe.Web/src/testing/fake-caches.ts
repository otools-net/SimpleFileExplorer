/**
 * The browser's cache storage (`caches`), in memory, for the service worker's specs and the shared files' inbox:
 * named caches of answers keyed by address. Install it with `vi.stubGlobal('caches', new FakeCaches())`.
 */
type CacheKey = Request | URL | string | { url: string };

function keyOf(key: CacheKey): string {
    return typeof key === 'string' ? key : key instanceof URL ? key.href : key.url;
}

/** One named cache. */
export class FakeCache {
    readonly entries = new Map<string, Response>();

    async put(key: CacheKey, response: Response): Promise<void> {
        this.entries.set(keyOf(key), response);
    }

    async match(key: CacheKey): Promise<Response | undefined> {
        return this.entries.get(keyOf(key))?.clone();
    }

    async keys(): Promise<{ url: string }[]> {
        return [...this.entries.keys()].map((url) => ({ url }));
    }

    async delete(key: CacheKey): Promise<boolean> {
        return this.entries.delete(keyOf(key));
    }
}

export class FakeCaches {
    readonly named = new Map<string, FakeCache>();

    async open(name: string): Promise<FakeCache> {
        if (!this.named.has(name)) this.named.set(name, new FakeCache());
        return this.named.get(name)!;
    }

    async has(name: string): Promise<boolean> {
        return this.named.has(name);
    }

    async match(key: CacheKey, options: { cacheName: string }): Promise<Response | undefined> {
        return this.named.get(options.cacheName)?.match(key);
    }

    async keys(): Promise<string[]> {
        return [...this.named.keys()];
    }

    async delete(name: string): Promise<boolean> {
        return this.named.delete(name);
    }

    /** Every address kept, in every cache. */
    kept(): string[] {
        return [...this.named.values()].flatMap((cache) => [...cache.entries.keys()]);
    }
}

export { keyOf as cacheKeyOf };

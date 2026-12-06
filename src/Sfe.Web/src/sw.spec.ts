/**
 * The service worker's rules (sw.ts): it keeps the app shell only, never anything the server answers for a person
 * (API answers, library files, thumbnails, the help, shared pages' data), and a new build replaces the shell at once.
 * The worker runs here on fakes of its global scope: its listeners, the cache storage and the network.
 */
import { cacheKeyOf as keyOf, FakeCaches } from './testing/fake-caches';

type Listener = (event: unknown) => void;

const SCOPE = 'http://localhost/sfe/';
const HTML = 'text/html; charset=utf-8';

/** An answer of the server, as the worker sees one of its own origin. */
function answer(body: string, type = 'text/javascript', headers: Record<string, string> = {}, status = 200): Response {
    const response = new Response(body, { status, headers: { 'Content-Type': type, ...headers } });
    Object.defineProperty(response, 'type', { value: 'basic' });
    return response;
}

function request(path: string, init: { mode?: string; method?: string } = {}): Request {
    const url = /^https?:/.test(path) ? path : SCOPE + path;
    return { url, method: init.method ?? 'GET', mode: init.mode ?? 'cors' } as Request;
}

const page = (path: string) => request(path, { mode: 'navigate' });

describe('service worker', () => {
    let listeners: Map<string, Listener>;
    let storage: FakeCaches;
    /** The server's answers by address; offline: every fetch fails. */
    let server: Map<string, () => Response>;
    let offline: boolean;
    let fetched: string[];

    beforeEach(async () => {
        listeners = new Map();
        storage = new FakeCaches();
        server = new Map();
        offline = false;
        fetched = [];
        vi.spyOn(window, 'addEventListener').mockImplementation((type: string, listener: unknown) => {
            listeners.set(type, listener as Listener);
        });
        const scope = window as unknown as Record<string, unknown>;
        scope['registration'] = { scope: SCOPE };
        scope['skipWaiting'] = () => Promise.resolve();
        scope['clients'] = { claim: () => Promise.resolve() };
        vi.stubGlobal('caches', storage);
        vi.stubGlobal('fetch', async (input: Request | URL | string) => {
            const url = keyOf(input);
            fetched.push(url);
            if (offline) throw new TypeError('Failed to fetch');
            return server.get(url)?.() ?? answer('missing', 'text/plain', {}, 404);
        });
        vi.resetModules();
        // @ts-expect-error: a script, not a module (it has no export)
        await import('./sw');
    });

    afterEach(() => {
        vi.restoreAllMocks();
        vi.unstubAllGlobals();
        const scope = window as unknown as Record<string, unknown>;
        delete scope['registration'];
        delete scope['skipWaiting'];
        delete scope['clients'];
    });

    /** Sends `request` to the worker: its answer (undefined when it leaves the request alone), once all is kept. */
    async function send(sent: Request): Promise<Response | undefined> {
        const work: Promise<unknown>[] = [];
        let answered: Promise<Response> | undefined;
        listeners.get('fetch')!({
            request: sent,
            waitUntil: (promise: Promise<unknown>) => work.push(promise),
            respondWith: (promise: Promise<Response>) => (answered = promise),
        });
        const response = await answered;
        await Promise.all(work);
        return response;
    }

    async function lifecycle(type: 'install' | 'activate', extra: object = {}): Promise<void> {
        const work: Promise<unknown>[] = [];
        listeners.get(type)!({ waitUntil: (promise: Promise<unknown>) => work.push(promise), ...extra });
        await Promise.all(work);
    }

    function serve(path: string, body: string, type = 'text/javascript', headers: Record<string, string> = {}): void {
        server.set(SCOPE + path, () => answer(body, type, headers));
    }

    const index = (main: string) => `<html><head><link rel="manifest" href="manifest.webmanifest" />
        <script src="theme-boot.js"></script><link rel="stylesheet" href="styles-STY-es01.css"></head>
        <body><script src="${main}" type="module"></script></body></html>`;

    it('never answers nor keeps what the server answers for a person', async () => {
        const never = [
            'api/v1/browse?path=Photos',
            'api/v1/config',
            'api/v1/files/raw/Photos/a.jpg',
            'api/v1/thumbnails/Photos/a.jpg',
            'api/v1/trickplay/files/Videos/a.mp4',
            'api/v1/help',
            'api/v1/help/files/user-guide/viewer.md',
            'api/v1/shared/abcdef/files?path=',
            'api/files/raw/Photos/chunk-ABCD1234.js',
            'dav/Photos/a.jpg',
            'openapi/v1.json',
            'flash/player.html',
            'pdfjs/pdf.worker.min.mjs',
            'main-AB_D12-4.js?path=x',
            'http://localhost/main-AB_D12-4.js',
            'http://other.example/sfe/main-AB_D12-4.js',
        ];
        for (const path of never) {
            serve(path.split('?')[0], 'secret', 'image/jpeg');
            expect(await send(request(path)), path).toBeUndefined();
            // A page opened in a tab: one at the top is the app's (its answer is kept only if it is the app).
            if (path.includes('/')) expect(await send(page(path)), path).toBeUndefined();
        }
        for (const path of ['api', 'dav', 'openapi', 'share-target'])
            expect(await send(page(path)), path).toBeUndefined();
        expect(await send(request('main-AB_D12-4.js', { method: 'POST' }))).toBeUndefined();
        expect(fetched).toEqual([]);
        expect(storage.kept()).toEqual([]);
    });

    it('keeps the page with what it loads, and opens it when the server is out of reach', async () => {
        serve('admin', index('main-AAAAAAAA.js'), HTML);
        for (const file of ['theme-boot.js', 'styles-STY-es01.css', 'main-AAAAAAAA.js', 'manifest.webmanifest'])
            serve(file, file);

        expect(await (await send(page('admin')))!.text()).toBe(index('main-AAAAAAAA.js'));
        expect(storage.kept().sort()).toEqual(
            [
                SCOPE,
                ...['main-AAAAAAAA.js', 'manifest.webmanifest', 'styles-STY-es01.css', 'theme-boot.js'].map(
                    (file) => SCOPE + file,
                ),
            ].sort(),
        );

        offline = true;
        expect(await (await send(page('view?path=a.txt')))!.text()).toBe(index('main-AAAAAAAA.js'));
        expect(await (await send(request('main-AAAAAAAA.js')))!.text()).toBe('main-AAAAAAAA.js');
        expect(await (await send(request('theme-boot.js')))!.text()).toBe('theme-boot.js');
    });

    it('asks the server for the page first, so an upgrade shows at once and replaces the old build', async () => {
        serve('', index('main-AAAAAAAA.js'), HTML);
        serve('main-AAAAAAAA.js', 'old');
        await send(page(''));

        // The server was upgraded: a new page, new files; the update page is its own (a 503 of the API follows).
        serve('', index('main-BBBBBBBB.js'), HTML);
        serve('main-BBBBBBBB.js', 'new');
        expect(await (await send(page('')))!.text()).toBe(index('main-BBBBBBBB.js'));

        const kept = storage.kept();
        expect(kept).toContain(SCOPE + 'main-BBBBBBBB.js');
        expect(kept).not.toContain(SCOPE + 'main-AAAAAAAA.js');
        offline = true;
        expect(await (await send(page('migration')))!.text()).toBe(index('main-BBBBBBBB.js'));
    });

    it('takes a file named by its content from the cache once kept', async () => {
        serve('chunk-Cc_C-ccC.js', 'chunk');
        serve('media/font-latin-400-normal-DDDDDDDD.woff2', 'font', 'font/woff2');

        await send(request('chunk-Cc_C-ccC.js'));
        await send(request('media/font-latin-400-normal-DDDDDDDD.woff2'));
        fetched = [];
        expect(await (await send(request('chunk-Cc_C-ccC.js')))!.text()).toBe('chunk');
        expect(await (await send(request('media/font-latin-400-normal-DDDDDDDD.woff2')))!.text()).toBe('font');
        expect(fetched).toEqual([]);
    });

    it('never keeps an answer the server said not to store, a refusal or a page that is not the app', async () => {
        serve('chunk-EEEEEEEE.js', 'chunk', 'text/javascript', { 'Cache-Control': 'no-store' });
        serve('login', 'not the app', 'text/plain');
        server.set(SCOPE + 'chunk-FFFFFFFF.js', () => answer('down', 'text/plain', {}, 503));
        server.set(SCOPE + 'migration', () => answer('<html>', HTML, {}, 503));

        await send(request('chunk-EEEEEEEE.js'));
        await send(request('chunk-FFFFFFFF.js'));
        await send(page('login'));
        await send(page('migration'));

        expect(storage.kept()).toEqual([]);
    });

    it('keeps files shared from another app for the page that uploads them, in place of earlier ones', async () => {
        (await storage.open('sfe-share-inbox')).entries.set(SCOPE + 'share-inbox/5', answer('earlier'));
        const photo = new File(['jpeg bytes'], 'IMG 1.jpg', { type: 'image/jpeg', lastModified: 1_700_000_000_000 });
        const form = { getAll: (name: string) => (name === 'files' ? [photo, 'not a file'] : []) };
        const shared = { ...request('share-target', { method: 'POST' }), formData: async () => form } as Request;

        const response = (await send(shared))!;

        expect([response.status, response.headers.get('Location')]).toEqual([303, SCOPE + 'received']);
        const inbox = storage.named.get('sfe-share-inbox')!;
        expect([...inbox.entries.keys()]).toEqual([SCOPE + 'share-inbox/0']);
        const kept = inbox.entries.get(SCOPE + 'share-inbox/0')!;
        expect(kept.headers.get('X-Sfe-Name')).toBe('IMG%201.jpg');
        expect(kept.headers.get('X-Sfe-Modified')).toBe('1700000000000');
        expect(kept.headers.get('Content-Type')).toBe('image/jpeg');
        // Nothing reached the server, nothing went into the shell's cache.
        expect(fetched).toEqual([]);
        expect(storage.named.has('sfe-shell-v1')).toBe(false);
    });

    it('sends to the page saying so when the shared files could not be kept', async () => {
        const shared = {
            ...request('share-target', { method: 'POST' }),
            formData: () => Promise.reject(new DOMException('quota', 'QuotaExceededError')),
        } as Request;

        const response = (await send(shared))!;

        expect(response.headers.get('Location')).toBe(SCOPE + 'received?failed=');
        expect(storage.named.has('sfe-share-inbox')).toBe(false);
    });

    it('keeps the page at install, and drops what an earlier worker kept at activation', async () => {
        serve('', index('main-AAAAAAAA.js'), HTML);
        (await storage.open('sfe-shell-v0')).entries.set(SCOPE, answer('old'));
        (await storage.open('sfe-share-inbox')).entries.set(SCOPE + 'share-inbox/0', answer('shared'));
        const addRoutes = vi.fn(() => Promise.resolve());
        vi.stubGlobal(
            'URLPattern',
            class {
                constructor(readonly init: { pathname: string }) {}
            },
        );

        await lifecycle('install', { addRoutes });
        await lifecycle('activate');

        expect(await storage.keys()).toEqual(['sfe-share-inbox', 'sfe-shell-v1']);
        expect(storage.named.get('sfe-shell-v1')!.entries.has(SCOPE)).toBe(true);
        const routes = (addRoutes.mock.calls[0] as unknown[][])[0] as { condition: { urlPattern: { init: object } } }[];
        expect(routes.map((route) => route.condition.urlPattern.init)).toEqual([
            { pathname: '/sfe/api/*' },
            { pathname: '/sfe/dav/*' },
        ]);
    });
});

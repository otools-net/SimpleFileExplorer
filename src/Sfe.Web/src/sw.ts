// The service worker of the installed app (agents/docs/features/pwa.md). It keeps the app shell only - the page, the
// scripts, styles, fonts and icons of the build - so that the app opens without a network, and never anything else:
// no API answer, no file of the library, no thumbnail, no help page, no shared page's data. Those depend on rights and
// change; they pass through untouched (the worker doesn't answer them). The page itself is always asked of the server
// first, so an upgrade shows at once (the update page too); the cache answers only when the server can't be reached.
//
// A classic script, compiled on its own like theme-boot.ts (`tsc -p tsconfig.boot.json`, into out-tsc/boot, copied
// next to index.html by angular.json). No import or export. Change SHELL_CACHE's number to drop every kept file.

/** The parts of the worker's global scope used here (lib.webworker isn't in this compilation). */
interface WorkerScope {
    registration: { scope: string };
    skipWaiting(): Promise<void>;
    clients: { claim(): Promise<void> };
    addEventListener(type: 'install' | 'activate', listener: (event: WorkerEvent) => void): void;
    addEventListener(type: 'fetch', listener: (event: WorkerFetchEvent) => void): void;
}

interface WorkerEvent {
    waitUntil(work: Promise<unknown>): void;
    /** Chromium's static routes: what the worker never sees (agents/docs/features/pwa.md). */
    addRoutes?(routes: unknown[]): Promise<void>;
}

interface WorkerFetchEvent extends WorkerEvent {
    request: Request;
    respondWith(response: Promise<Response>): void;
}

/** What a request is to the shell; null: none of it, the worker leaves it alone. */
type ShellPart = 'page' | 'hashed' | 'static';

const worker = self as unknown as WorkerScope;
const SHELL_CACHE = 'sfe-shell-v1';
const SHELL_PREFIX = 'sfe-shell-';
/** The app's address (with its virtual directory): the worker's scope, and the key of the page kept. */
const SHELL_SCOPE = new URL(worker.registration.scope);
/** The first segments of the server's own routes: never the app's page, even when opened in a tab. */
const SERVER_SEGMENTS = new Set(['api', 'dav', 'openapi', 'share-target']);
/**
 * A build's file named by its content (main-UIG7K4GN.js, chunk-B80-Hh6j.js, media/font-SPAYGEOD.woff2): it never
 * changes. The same names as clean-output.mjs's.
 */
const HASHED_FILE =
    /^(?:(?:chunk|main|polyfills|styles|worker)-[\w-]{8}\.(?:js|css)|media\/[\w.-]+-[A-Z0-9]{8}\.(?:woff2?|ttf))$/;
/** The build's other files at its top: the boot script, the logo, the manifest, the icons. */
const STATIC_FILE = /^(?:[\w.-]+\.(?:js|css|svg|png|webmanifest)|icons\/[\w.-]+\.png)$/;
/** What the page loads by itself (src="…", href="…"), kept with it. */
const PAGE_FILE = /(?:src|href)="((?:icons\/)?[\w.-]+\.(?:js|css|svg|png|webmanifest))"/g;

/** The path below the scope of a request for the shell, else null (another site, another app, not a GET). */
function shellPath(request: Request): string | null {
    if (request.method !== 'GET') return null;
    const url = new URL(request.url);
    if (url.origin !== SHELL_SCOPE.origin || !url.pathname.startsWith(SHELL_SCOPE.pathname)) return null;
    return url.pathname.slice(SHELL_SCOPE.pathname.length);
}

/**
 * What `request` is to the shell. The app's pages are one level deep (app.routes.ts): any other page opened - a file
 * in a tab, the API's documentation - is the server's.
 */
function shellPart(request: Request): ShellPart | null {
    const path = shellPath(request);
    if (path === null) return null;
    if (request.mode === 'navigate') return path.includes('/') || SERVER_SEGMENTS.has(path) ? null : 'page';
    if (new URL(request.url).search || path === 'sw.js') return null;
    if (HASHED_FILE.test(path)) return 'hashed';
    return STATIC_FILE.test(path) ? 'static' : null;
}

/** An answer worth keeping: whole, from this origin, and not one the server said never to store. */
function keepable(response: Response): boolean {
    return (
        response.status === 200 &&
        response.type === 'basic' &&
        !response.redirected &&
        !/no-store/i.test(response.headers.get('Cache-Control') ?? '')
    );
}

function isPage(response: Response): boolean {
    return keepable(response) && (response.headers.get('Content-Type') ?? '').startsWith('text/html');
}

/** Fetches `url` and keeps it when it can be kept. */
async function keepFile(cache: Cache, url: URL): Promise<void> {
    const response = await fetch(url, { cache: 'no-cache' });
    if (keepable(response)) await cache.put(url, response);
}

/**
 * Keeps the page answered by the server. A page that differs from the one kept is a new build: everything kept for
 * the old one goes, and what the new page loads is fetched with it.
 */
async function keepPage(response: Response): Promise<void> {
    const cache = await caches.open(SHELL_CACHE);
    const text = await response.clone().text();
    const kept = await cache.match(SHELL_SCOPE);
    if (kept && (await kept.text()) === text) return;
    for (const key of await cache.keys()) await cache.delete(key);
    await cache.put(SHELL_SCOPE, response);
    const files = [...text.matchAll(PAGE_FILE)].map((match) => new URL(match[1], SHELL_SCOPE));
    await Promise.all(files.map((url) => keepFile(cache, url).catch(() => undefined)));
}

/** A page of the app: the server's answer, else (no network) the page kept. */
async function answerPage(event: WorkerFetchEvent): Promise<Response> {
    try {
        const response = await fetch(event.request);
        if (isPage(response)) event.waitUntil(keepPage(response.clone()).catch(() => undefined));
        return response;
    } catch {
        const kept = await caches.match(SHELL_SCOPE, { cacheName: SHELL_CACHE });
        return kept ?? Response.error();
    }
}

/** A file named by its content: the one kept, else fetched and kept. */
async function answerHashed(event: WorkerFetchEvent): Promise<Response> {
    const cache = await caches.open(SHELL_CACHE);
    const kept = await cache.match(event.request);
    if (kept) return kept;
    const response = await fetch(event.request);
    if (keepable(response)) event.waitUntil(cache.put(event.request, response.clone()));
    return response;
}

/** Another file of the build: the server's, kept; the one kept when the server can't be reached. */
async function answerStatic(event: WorkerFetchEvent): Promise<Response> {
    const cache = await caches.open(SHELL_CACHE);
    try {
        const response = await fetch(event.request);
        if (keepable(response)) event.waitUntil(cache.put(event.request, response.clone()));
        return response;
    } catch {
        return (await cache.match(event.request)) ?? Response.error();
    }
}

/** Files shared to SFE wait here for the page `received` (app/core/browser/received-inbox.ts: same names). */
const SHARE_CACHE = 'sfe-share-inbox';
/** The manifest's `share_target` action: Android posts the shared files there. */
const SHARE_TARGET = 'share-target';

function isShare(request: Request): boolean {
    const url = new URL(request.url);
    return (
        request.method === 'POST' &&
        url.origin === SHELL_SCOPE.origin &&
        url.pathname === SHELL_SCOPE.pathname + SHARE_TARGET
    );
}

/**
 * Files shared from another app (Android's share sheet): kept in their own cache, in place of any shared before and
 * never uploaded, for the page `received`, which asks the folder and uploads them with the person's rights. Nothing
 * reaches the server here. `received?failed` when they couldn't be kept (too large for the browser's storage).
 */
async function receiveShare(request: Request): Promise<Response> {
    const page = new URL('received', SHELL_SCOPE);
    try {
        const form = await request.formData();
        const files = form.getAll('files').filter((value): value is File => typeof value !== 'string');
        await caches.delete(SHARE_CACHE);
        const cache = await caches.open(SHARE_CACHE);
        for (const [index, file] of files.entries()) {
            const headers = {
                'Content-Type': file.type || 'application/octet-stream',
                'X-Sfe-Name': encodeURIComponent(file.name),
                'X-Sfe-Modified': String(file.lastModified),
            };
            await cache.put(new URL(`share-inbox/${index}`, SHELL_SCOPE), new Response(file, { headers }));
        }
    } catch {
        await caches.delete(SHARE_CACHE).catch(() => false);
        page.searchParams.set('failed', '');
    }
    return Response.redirect(page.href, 303);
}

const ANSWERS: Record<ShellPart, (event: WorkerFetchEvent) => Promise<Response>> = {
    page: answerPage,
    hashed: answerHashed,
    static: answerStatic,
};

/** Where Chromium may skip the worker altogether (its static routes): the server's routes. */
function serverRoutes(): unknown[] {
    const Pattern = (globalThis as { URLPattern?: new (init: { pathname: string }) => unknown }).URLPattern;
    if (!Pattern) return [];
    return ['api', 'dav'].map((segment) => ({
        condition: { urlPattern: new Pattern({ pathname: `${SHELL_SCOPE.pathname}${segment}/*` }) },
        source: 'network',
    }));
}

/** Installs at once (the shell is always asked of the server first: no old page to protect), with the page kept. */
async function install(event: WorkerEvent): Promise<void> {
    const routes = serverRoutes();
    if (event.addRoutes && routes.length) await event.addRoutes(routes).catch(() => undefined);
    try {
        const response = await fetch(SHELL_SCOPE, { cache: 'no-cache' });
        if (isPage(response)) await keepPage(response);
    } catch {
        // No network: the page is kept at its next load.
    }
    await worker.skipWaiting();
}

/**
 * Takes the open pages and drops what earlier versions of the worker kept. No navigation preload: it would also fetch
 * the pages the worker leaves alone (a file opened in a tab) a second time.
 */
async function activate(): Promise<void> {
    const names = await caches.keys();
    const old = names.filter((name) => name.startsWith(SHELL_PREFIX) && name !== SHELL_CACHE);
    await Promise.all(old.map((name) => caches.delete(name)));
    await worker.clients.claim();
}

worker.addEventListener('install', (event) => event.waitUntil(install(event)));
worker.addEventListener('activate', (event) => event.waitUntil(activate()));
worker.addEventListener('fetch', (event) => {
    if (isShare(event.request)) {
        event.respondWith(receiveShare(event.request));
        return;
    }
    const part = shellPart(event.request);
    if (part) event.respondWith(ANSWERS[part](event));
});

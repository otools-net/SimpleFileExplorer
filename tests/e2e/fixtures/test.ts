// The `test` every spec imports: Playwright's, signed in as `account` (default the administrator), and failing on
// what a user wouldn't see but is still a bug: console errors, uncaught page errors, CSP violations, server errors.
// On a phone, the screen a test ends on is checked too (`layoutCheck`): no sideways scroll, nothing cut off, no tap
// target under 24 px.
import { test as base, expect, type Page } from '@playwright/test';
import fs from 'node:fs';
import path from 'node:path';
import { auth, library, type Account } from '../paths';
import { expectFitsScreen, expectNothingCut, expectTapTargets } from './layout';

type Options = {
    /** Who is signed in: `test.use({ account: 'sam' })`. */
    account: Account;
    /**
     * Console errors a spec expects (a refused request it provokes...): matched against the message. One expression
     * (`/a|b/`): `test.use` takes an array as `[value, options]`.
     */
    allowedErrors: RegExp | null;
    /** The CPU slowed this many times (Chromium only): a phone's speed on a desktop (project `android-slow`). */
    cpuSlowdown: number;
    /**
     * The screen the test ends on fits the phone, nothing cut off, its targets ≥ 24 px. Off (`false`) for a test that
     * ends on a state made on purpose (a measurement, a probe), with a comment saying why.
     */
    layoutCheck: boolean;
};

/**
 * This worker's test's scratch folder, and whether its teardown removed it (that comes before the guard's end). The
 * other tests' scratch folders come and go meanwhile: a page listing `Scratch` (folder-order.spec.ts goes up to it)
 * or still loading the pictures of its own removed folder gets 404s that are not the app's errors (under load).
 */
const scratchState: { own: string | null; removed: boolean } = { own: null, removed: false };

/** A 404 of a file in a scratch folder that is not, or no longer, this test's. */
function goneScratch(url: string): boolean {
    let address = url;
    try {
        address = decodeURIComponent(url);
    } catch {
        /* not encoded */
    }
    const folder = /\/Scratch\/([^/?#]+)\//.exec(address)?.[1];
    return !!folder && (`Scratch/${folder}` !== scratchState.own || scratchState.removed);
}

declare global {
    interface Window {
        /** How many tap clicks `tapsWithoutKeys` gave back the keys of their finger. */
        __sfeTapKeysFixed?: number;
    }
}

/**
 * WebKit (Playwright 1.64 on Windows) sometimes gives a tap's `click` `shiftKey: true`, though Playwright sends no key
 * and the tap's pointer events have none: the app then does what Shift+click does (a link opens in a new tab, the
 * router leaves it to the browser), and the viewer or the folder never opens (design, models, office, stacks,
 * folder-filter on iPhone, 2026-12). A finger has no keys: in the WebKit touch projects, a click that comes within a
 * second of a finger's `pointerdown` reads that finger's keys (counted in `__sfeTapKeysFixed`, annotated by `tapKeys`).
 * Runs in the page, before the app's own listeners.
 */
function tapsWithoutKeys(): void {
    const keys = ['shiftKey', 'ctrlKey', 'altKey', 'metaKey'] as const;
    let finger: { event: PointerEvent; at: number } | null = null;
    const capture = { capture: true };
    addEventListener(
        'pointerdown',
        (event) => (finger = event.pointerType === 'touch' ? { event, at: performance.now() } : null),
        capture,
    );
    addEventListener(
        'click',
        (event) => {
            if (!finger || !event.isTrusted || event.detail === 0 || performance.now() - finger.at > 1000) return;
            const down = finger.event;
            const wrong = keys.filter((key) => event[key] !== down[key]);
            for (const key of wrong) Object.defineProperty(event, key, { value: down[key] });
            if (wrong.length) window.__sfeTapKeysFixed = (window.__sfeTapKeysFixed ?? 0) + 1;
        },
        capture,
    );
}

export const test = base.extend<
    Options & { guard: void; slowCpu: void; finalLayout: void; tapKeys: void; scratch: string }
>({
    /**
     * A folder of this test's own, for what changes files (workers run in parallel on one library): `Scratch/<id>`
     * with three sample photos (`A.jpg`, `B.jpg`, `C.jpg`) and an empty folder `Inside`; removed after the test.
     */
    scratch: async ({}, use, testInfo) => {
        const run = `${testInfo.testId}-${testInfo.repeatEachIndex}-${testInfo.retry}`;
        const relative = `Scratch/${testInfo.project.name}-${run}`;
        const folder = path.join(library, relative);
        fs.rmSync(folder, { recursive: true, force: true });
        fs.mkdirSync(path.join(folder, 'Inside'), { recursive: true });
        for (const [name, from] of [
            ['A.jpg', 'Photos/2025 Mountains/Summit.jpg'],
            ['B.jpg', 'Photos/2025 Mountains/Blue hour.jpg'],
            ['C.jpg', 'Photos/Sunrise.jpg'],
        ])
            fs.copyFileSync(path.join(library, from), path.join(folder, name));
        scratchState.own = relative;
        await use(relative);
        scratchState.removed = true;
        // The app may still hold it open for a moment (Windows: EPERM): retried, and never a failure of the test.
        try {
            fs.rmSync(folder, { recursive: true, force: true, maxRetries: 10, retryDelay: 200 });
        } catch {
            /* left for the next run's server start, which empties the library */
        }
    },
    account: ['admin', { option: true }],
    allowedErrors: [null, { option: true }],
    cpuSlowdown: [1, { option: true }],
    layoutCheck: [true, { option: true }],
    finalLayout: [
        async ({ page, layoutCheck, isMobile }, use, testInfo) => {
            await use();
            // Only after a test that passed (a failure says more than its layout), on a phone, on one of the app's
            // pages.
            if (
                !layoutCheck ||
                !isMobile ||
                testInfo.status !== testInfo.expectedStatus ||
                testInfo.status !== 'passed' ||
                page.isClosed() ||
                !page.url().startsWith('http')
            )
                return;
            await test.step('the final screen fits the phone', async () => {
                await expectFitsScreen(page);
                await expectNothingCut(page);
                await expectTapTargets(page);
            });
        },
        { auto: true },
    ],
    slowCpu: [
        async ({ page, cpuSlowdown, browserName }, use) => {
            if (cpuSlowdown > 1 && browserName === 'chromium') {
                const cdp = await page.context().newCDPSession(page);
                await cdp.send('Emulation.setCPUThrottlingRate', { rate: cpuSlowdown });
            }
            await use();
        },
        { auto: true },
    ],
    tapKeys: [
        async ({ page, browserName, hasTouch }, use, testInfo) => {
            if (browserName !== 'webkit' || !hasTouch) return use();
            await page.addInitScript(tapsWithoutKeys);
            await use();
            const fixed = page.isClosed() ? 0 : await page.evaluate(() => window.__sfeTapKeysFixed ?? 0).catch(() => 0);
            if (fixed) testInfo.annotations.push({ type: 'tap keys', description: `${fixed} click(s) without Shift` });
        },
        { auto: true },
    ],
    storageState: async ({ account }, use) => use(auth(account)),
    guard: [
        async ({ page, allowedErrors }, use) => {
            // Set up before `scratch`, which a test may not use.
            Object.assign(scratchState, { own: null, removed: false });
            const problems: string[] = [];
            const allowed = (text: string) => allowedErrors?.test(text) ?? false;
            // WebKit reports a request that leaving the page cancelled as "… due to access control checks" (the app has
            // one origin, nothing else gives it), and a `@defer` block whose chunk was loading then fails with NG0750
            // (any browser; the page started in the second before: the listing's dialogs, the sidebar's My favourites):
            // forgiven when the page navigates within the second; any other time they count.
            let cancelled: { text: string; at: number }[] = [];
            page.on('framenavigated', (frame) => {
                if (frame === page.mainFrame()) cancelled = cancelled.filter((each) => Date.now() - each.at > 1000);
            });
            page.on('console', (message) => {
                // A video's trickplay description (not a sheet) answers 404 until it is made, or outside the
                // trickplay's folders: the app asks, by design (TrickplayEndpoints `GetTrickplay`); the browser logs
                // it. Only with ffmpeg.
                if (
                    /^Failed to load resource: .*404/.test(message.text()) &&
                    /\/api\/v1\/trickplay\/files\/[^?]+(\?(?!.*\bsheet=).*)?$/.test(message.location().url)
                )
                    return;
                // Another test's scratch folder, or this one's once removed (`scratchState`).
                if (/^Failed to load resource: .*404/.test(message.text()) && goneScratch(message.location().url))
                    return;
                // A failed load names its address (the browser's message doesn't).
                const text = message.text().startsWith('Failed to load resource')
                    ? `${message.text()} ${message.location().url}`
                    : message.text();
                if (message.type() !== 'error' || allowed(text)) return;
                // The browser's notice that a ResizeObserver's callback resized what it observes: the rest comes at
                // the next frame, as the specification says (a loop that never settles would show as a page that
                // never comes to rest). The app's global error listener logs it as "ERROR Error: …"; WebKit raises it
                // now and then.
                if (/^ERROR Error: ResizeObserver loop completed with undelivered notifications\.$/.test(text)) return;
                if (/\bNG0750\b/.test(text)) cancelled.push({ text: `console: ${text}`, at: Date.now() });
                else problems.push(`console: ${text}`);
            });
            page.on('pageerror', (error) => {
                if (allowed(error.message)) return;
                if (/due to access control checks\.$/.test(error.message))
                    cancelled.push({ text: `page error: ${error.message}`, at: Date.now() });
                else problems.push(`page error: ${error.message}`);
            });
            page.on('response', (response) => {
                if (response.status() >= 500 && !allowed(response.url()))
                    problems.push(`server: ${response.status()} ${response.request().method()} ${response.url()}`);
            });
            await page.addInitScript(() => {
                document.addEventListener('securitypolicyviolation', (event) =>
                    console.error(`CSP violation: ${event.violatedDirective} ${event.blockedURI}`),
                );
            });
            await use();
            expect([...problems, ...cancelled.map((each) => each.text)], 'errors while the test ran').toEqual([]);
        },
        { auto: true },
    ],
});

export { expect };

/** Opens the listing of `folder` (root-relative, `/` separators) and waits for its items. */
export async function openFolder(page: Page, folder: string): Promise<void> {
    await page.goto(`./?path=${encodeURIComponent(folder)}`);
    await expect(page.locator('sfe-listing [data-path]').first()).toBeVisible();
}

/**
 * Scans started by other tests (their Scratch folders, on the shared server) show no panel in this page: the server
 * answers its scan status as idle. For tests a panel coming in would disturb (a held finger: the page moves under it
 * and the hold ends; a scroll position compared); call it before the page opens. listing.spec.ts tests the panel.
 */
export async function quietScans(page: Page): Promise<void> {
    await page.route(/\/api\/v1\/scan(\?.*)?$/, async (route) => {
        if (route.request().method() !== 'GET') return route.fallback();
        const response = await route.fetch();
        await route.fulfill({ response, json: { ...(await response.json()), state: 'idle' } });
    });
}

/**
 * Toasts hidden in this page. Every page signs in as the one administrator, so other tests' background tasks (sync
 * runs, extractions) end with a toast (8 s) in this page too, above the selection bar, a tile or a chip: Playwright's
 * taps waited for them (16 s, a timing test past its minute) and held fingers (fixtures/touch.ts `uncovered`) gave up
 * on a stream of them. For tests whose gestures they would cover and that check no toast; call it before the page
 * opens. Through the element's style (a style sheet would be refused by the app's CSP).
 */
export async function quietToasts(page: Page): Promise<void> {
    await page.addInitScript(() => {
        new MutationObserver((_, observer) => {
            const toasts = document.querySelector<HTMLElement>('sfe-toasts');
            if (!toasts) return;
            toasts.style.setProperty('display', 'none', 'important');
            observer.disconnect();
        }).observe(document, { childList: true, subtree: true });
    });
}

/** A listed file or folder by its root-relative path. */
export const item = (page: Page, itemPath: string) => page.locator(`sfe-listing [data-path="${itemPath}"]`);

/** Phones up to 640 px wide show menus and popups as sheets at the bottom (styles/phone-sheets.css). */
export const isSheetWidth = (page: Page) => page.viewportSize()!.width <= 640;

/** Closes the open menu as a user would: a tap on the sheet's backdrop, or Esc where the menu is a popup. */
export async function closeMenu(page: Page): Promise<void> {
    const backdrop = page.locator('.item-menu-backdrop');
    if (await backdrop.isVisible()) await backdrop.tap({ position: { x: 20, y: 20 } });
    else await page.keyboard.press('Escape');
    await expect(page.locator('.item-menu[role="menu"]')).toBeHidden();
}

// The installed app (agents/docs/features/pwa.md): the manifest and its icons, the service worker keeping the app
// shell only (opened without a network, an upgrade taken at once, API answers never kept), and the ⋮ menu's
// "Install SFE" on Android (the browser's offer) and on an iPhone (the help's steps). The other specs block the
// worker (playwright.config.ts); these allow it.
import type { Page } from '@playwright/test';
import { closeMenu, expect, openFolder, test } from '../fixtures/test';

const SHELL = 'sfe-shell-v1';

/** The worker controls the page and has kept the page (it keeps it at install, and again at each load). */
async function workerReady(page: Page): Promise<void> {
    await page.evaluate(() => navigator.serviceWorker.ready);
    if (!(await page.evaluate(() => Boolean(navigator.serviceWorker.controller)))) await page.reload();
    await expect
        .poll(() =>
            page.evaluate(async (name) => Boolean(await (await caches.open(name)).match(document.baseURI)), SHELL),
        )
        .toBe(true);
}

/** Every address the worker keeps, in every cache. */
function kept(page: Page): Promise<string[]> {
    return page.evaluate(async () => {
        const urls: string[] = [];
        for (const name of await caches.keys())
            for (const key of await (await caches.open(name)).keys()) urls.push(key.url);
        return urls;
    });
}

test.describe('installed app', () => {
    test('the manifest is served, names the app and its icons, and stays inside the app', async ({ page, request }) => {
        await page.goto('./');
        const href = await page.locator('link[rel="manifest"]').getAttribute('href');
        const address = new URL(href!, page.url());
        const answer = await request.get(address.href);
        expect(answer.status()).toBe(200);
        expect(answer.headers()['content-type']).toContain('application/manifest+json');
        const manifest = await answer.json();
        expect(manifest).toMatchObject({ name: 'Simple File Explorer', short_name: 'SFE', display: 'standalone' });
        // Relative: the app may live under a virtual directory.
        expect([manifest.id, manifest.start_url, manifest.scope]).toEqual(['./', './', './']);
        const sizes = manifest.icons.map((icon: { sizes: string; purpose: string }) => `${icon.sizes} ${icon.purpose}`);
        expect(sizes).toEqual(expect.arrayContaining(['192x192 any', '512x512 any', '512x512 maskable']));
        for (const icon of manifest.icons as { src: string; type: string }[]) {
            const file = await request.get(new URL(icon.src, address).href);
            expect(file.status(), icon.src).toBe(200);
            expect(file.headers()['content-type'], icon.src).toBe(icon.type);
        }
        const apple = await page.locator('link[rel="apple-touch-icon"]').getAttribute('href');
        expect((await request.get(new URL(apple!, page.url()).href)).status()).toBe(200);
    });

    test.describe('service worker', () => {
        // Offline, the app's own calls fail: the browser logs each.
        test.use({ serviceWorkers: 'allow', allowedErrors: /ERR_INTERNET_DISCONNECTED/ });
        test.skip(({ browserName }) => browserName !== 'chromium', 'Playwright drives service workers in Chromium');

        test('opens the app without a network, and never keeps an API answer', async ({ page, context }) => {
            await openFolder(page, 'Photos');
            await workerReady(page);
            await openFolder(page, 'Photos');
            await expect(page.locator('sfe-listing img').first()).toBeVisible();

            const urls = await kept(page);
            expect(urls.length).toBeGreaterThan(3);
            expect(urls.filter((url) => /\/(api|dav|openapi)\//.test(url))).toEqual([]);

            await context.setOffline(true);
            await page.reload();
            // The app itself starts (its scripts and styles from the cache); what it asks of the server fails.
            await expect(page.locator('sfe-root > *').first()).toBeAttached();
            const config = await page.evaluate(() =>
                fetch('api/v1/config').then(
                    () => 'answered',
                    () => 'failed',
                ),
            );
            expect(config).toBe('failed');
            await context.setOffline(false);
        });

        test('an upgrade replaces the kept app at the next load', async ({ page }) => {
            await page.goto('./');
            await workerReady(page);
            // As if the server had been upgraded since: the worker holds an earlier build.
            await page.evaluate(async (name) => {
                const cache = await caches.open(name);
                const old = { headers: { 'Content-Type': 'text/html' } };
                await cache.put(document.baseURI, new Response('<p id="old-build">old</p>', old));
                await cache.put(new URL('main-OLDBUILD.js', document.baseURI), new Response('', old));
            }, SHELL);

            await page.reload();
            await expect(page.locator('#old-build')).toHaveCount(0);
            await expect(page.locator('sfe-root > *').first()).toBeAttached();
            await expect.poll(() => kept(page)).not.toContain(new URL('main-OLDBUILD.js', page.url()).href);
            const index = await page.evaluate(async (name) => {
                const kept = await (await caches.open(name)).match(document.baseURI);
                return kept ? kept.text() : '';
            }, SHELL);
            expect(index).toContain('<sfe-root>');
        });
    });

    test.describe('share target', () => {
        test.use({ serviceWorkers: 'allow' });
        test.skip(({ browserName }) => browserName !== 'chromium', 'Android Chrome is the share target');

        test('files shared from another app are uploaded into the folder picked', async ({ page, scratch }) => {
            await page.goto('./');
            await workerReady(page);
            // What Android does when SFE is picked in the share sheet: a form posted to the manifest's action.
            await page.evaluate(() => {
                const form = Object.assign(document.createElement('form'), {
                    action: 'share-target',
                    method: 'post',
                    enctype: 'multipart/form-data',
                });
                const input = Object.assign(document.createElement('input'), { type: 'file', name: 'files' });
                const files = new DataTransfer();
                files.items.add(new File(['shared bytes'], 'Shared note.txt', { type: 'text/plain' }));
                input.files = files.files;
                form.append(input);
                document.body.append(form);
                form.submit();
            });

            await page.waitForURL(/\/received$/);
            await expect(page.locator('main.received')).toContainText('You shared one file with SFE');
            const [top, own] = scratch.split('/');
            for (const folder of [top, own, 'Inside'])
                await page.locator('.transfer-folder', { hasText: folder }).first().tap();
            await expect(page.locator('.transfer-crumbs strong')).toHaveText('Inside');
            await page.locator('[data-upload]').tap();

            await page.waitForURL((url) => url.searchParams.get('path') === `${scratch}/Inside`);
            await expect(page.locator(`sfe-listing [data-path="${scratch}/Inside/Shared note.txt"]`)).toBeVisible();
            expect(await page.evaluate(async () => (await caches.keys()).includes('sfe-share-inbox'))).toBe(false);
        });
    });

    test('the ⋮ menu offers to install SFE when the browser does', async ({ page, browserName }) => {
        await openFolder(page, 'Photos');
        const menu = page.locator('sfe-main-menu #menu');
        const entry = menu.getByRole('menuitem', { name: 'Install SFE' });
        await page.getByRole('button', { name: 'More', exact: true }).tap();
        if (browserName === 'webkit') {
            // Safari has no offer of its own: the entry opens the help's steps for Add to Home Screen.
            await expect(entry).toHaveAttribute(
                'href',
                /help\?page=user-guide%2Fphones\.md#add-sfe-to-the-home-screen/,
            );
            return;
        }
        await expect(entry).toHaveCount(0);
        await closeMenu(page);

        // Chromium's offer, as it comes when the app can be installed.
        await page.evaluate(() => {
            const offer = Object.assign(new Event('beforeinstallprompt', { cancelable: true }), {
                prompt: () => {
                    (window as unknown as { sfePrompted: boolean }).sfePrompted = true;
                    return Promise.resolve();
                },
            });
            window.dispatchEvent(offer);
        });
        await page.getByRole('button', { name: 'More', exact: true }).tap();
        await entry.tap();
        expect(await page.evaluate(() => (window as unknown as { sfePrompted?: boolean }).sfePrompted)).toBe(true);
    });
});

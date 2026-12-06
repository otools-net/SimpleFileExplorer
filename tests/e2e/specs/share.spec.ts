// The page that people without an account see when they open a share link (`share#<token>`,
// agents/docs/features/public-shares.md, §5): made through the owner's API here (the share dialog comes later), opened
// signed out, on every phone. Each test opens from an address of its own (`X-Forwarded-For`, which the app takes from
// this computer's proxy): the share routes' limits per address would otherwise join the tests of every worker.
import { request, type APIRequestContext, type Page } from '@playwright/test';
import { auth, baseURL } from '../paths';
import { expect, test } from '../fixtures/test';
import { tapWhenSettled } from '../fixtures/touch';

const headers = { 'X-SFE-Request': '1' };

/** What the owner's route answers for a share made. */
interface MadeShare {
    id: number;
    link: string;
}

let admin: APIRequestContext;

test.beforeAll(async () => {
    admin = await request.newContext({ baseURL, storageState: auth('admin'), extraHTTPHeaders: headers });
    // Shares are off until an administrator turns them on for the space.
    const on = await admin.patch('api/v1/settings?level=tenant', { data: { values: { 'shares.enabled': true } } });
    expect(on.ok(), await on.text()).toBe(true);
});

test.afterAll(async () => {
    await admin.dispose();
});

/** A share made by the administrator, as the share dialog will (`POST me/shares`). */
async function makeShare(body: Record<string, unknown>): Promise<MadeShare> {
    const made = await admin.post('api/v1/me/shares', { data: body });
    expect(made.status(), await made.text()).toBe(201);
    return (await made.json()) as MadeShare;
}

let addresses = 0;

/**
 * Opens a share link in `page` as a guest: signed out, from an address of its own; records every request the page
 * makes from then on.
 */
async function openAsGuest(page: Page, share: MadeShare): Promise<string[]> {
    await page.context().clearCookies();
    const address = `10.${80 + test.info().parallelIndex}.${process.pid % 250}.${++addresses}`;
    await page.setExtraHTTPHeaders({ 'X-Forwarded-For': address });
    const requests: string[] = [];
    page.on('request', (sent) => requests.push(sent.url()));
    await page.goto(share.link);
    return requests;
}

/** The app's own address of a request (from its base), or null for another site. */
function appPath(url: string): string | null {
    return url.startsWith(baseURL) ? url.slice(baseURL.length) : null;
}

test('@smoke a shared folder shows its pictures and the viewer, and the page calls only the guests’ routes', async ({
    page,
}) => {
    const share = await makeShare({ path: 'Photos/2025 Mountains', label: 'Mountains' });

    const requests = await openAsGuest(page, share);
    await expect(page.getByRole('heading', { name: 'Mountains', level: 1 })).toBeVisible();
    const tile = page.locator('article[data-share-path="Summit.jpg"]');
    // Previews load as they come near the screen (a phone held sideways shows one row).
    await tile.scrollIntoViewIfNeeded();
    await expect(tile.locator('img.loaded')).toBeVisible();
    await tapWhenSettled(page, tile.locator('.info .item-link'));
    const viewer = page.locator('dialog.share-viewer');
    await expect(viewer).toBeVisible();
    await expect(viewer.locator('.viewer-title strong')).toHaveText('Summit.jpg');
    await expect(viewer.locator('.viewer-stage img')).toBeVisible();
    await viewer.getByRole('button', { name: 'Next file' }).tap();
    await expect(viewer.locator('.viewer-title strong')).toHaveText('Valley at noon.jpg');
    await viewer.getByRole('button', { name: 'Close' }).tap();
    await expect(viewer).toBeHidden();

    const paths = requests.map(appPath);
    expect(
        paths.filter((path) => path === null),
        'requests to other sites',
    ).toEqual([]);
    const api = (paths as string[]).filter((path) => path.startsWith('api/'));
    expect(api.length).toBeGreaterThan(0);
    expect(
        api.filter((path) => !path.startsWith('api/v1/shared/')),
        'app routes the page called',
    ).toEqual([]);
    expect(
        requests.some((url) => url.includes(share.link.split('#')[1])),
        'the token in an address',
    ).toBe(false);
});

test.describe('a link with a password', () => {
    // The wrong password answers 403, which the browser logs: the page says it instead.
    test.use({ allowedErrors: /403/ });

    test('asks it, says when it is wrong, then shows the shared text file', async ({ page }) => {
        const share = await makeShare({ path: 'Documents/Packing list.txt', password: 'hut-key-2025' });

        await openAsGuest(page, share);
        const field = page.locator('#share-password');
        await expect(field).toBeVisible();
        await field.fill('wrong-password');
        await page.getByRole('button', { name: 'Open' }).tap();
        await expect(page.getByRole('alert')).toContainText('The password is wrong');
        await field.fill('hut-key-2025');
        await page.getByRole('button', { name: 'Open' }).tap();

        // A share of one file shows it at once.
        const viewer = page.locator('dialog.share-viewer');
        await expect(viewer.locator('.viewer-title strong')).toHaveText('Packing list.txt');
        await expect(viewer.locator('.cm-content')).toContainText('Sun cream');
    });
});

test.describe('a view-only share', () => {
    test('says that downloads are off, offers none, and still shows the pictures', async ({ page }) => {
        const share = await makeShare({ path: 'Photos/Family', allowDownload: false });

        await openAsGuest(page, share);
        await expect(page.locator('[data-share-download-note]')).toContainText("doesn't allow downloads");
        await expect(page.locator('[data-share-zip]')).toHaveCount(0);
        await tapWhenSettled(page, page.locator('article[data-share-path="Picnic.jpg"] .info .item-link'));
        const viewer = page.locator('dialog.share-viewer');
        await expect(viewer.locator('.viewer-stage img')).toBeVisible();
        await expect(viewer.locator('[data-share-download]')).toHaveCount(0);
        await viewer.getByRole('button', { name: 'Close' }).tap();
    });
});

test.describe('documents of a view-only share', () => {
    // epub.js asks every book for Apple's optional display options (404 when it has none); its pages' frame runs no
    // scripts (epub-reader.md).
    test.use({ allowedErrors: /status of 404|frame is sandboxed/ });

    test('shows a Markdown file, a PDF and an EPUB book without counting a download', async ({ page }) => {
        const share = await makeShare({ path: 'Documents', allowDownload: false, showSubfolders: false });

        await openAsGuest(page, share);
        const viewer = page.locator('dialog.share-viewer');
        await tapWhenSettled(page, page.locator('article[data-share-path="Notes.md"] .info .item-link'));
        await expect(viewer.locator('.viewer-title strong')).toHaveText('Notes.md');
        await expect(viewer.locator('sfe-markdown-view')).toBeVisible();
        await viewer.getByRole('button', { name: 'Close' }).tap();

        await tapWhenSettled(page, page.locator('article[data-share-path="Hut handbook.pdf"] .info .item-link'));
        await expect(viewer.locator('sfe-pdf-view canvas').first()).toBeVisible({ timeout: 15_000 });
        await viewer.getByRole('button', { name: 'Close' }).tap();

        await tapWhenSettled(page, page.locator('article[data-share-path="Hut stories.epub"] .info .item-link'));
        const book = viewer.locator('sfe-epub-view');
        await expect(book.locator('[data-next]')).toBeEnabled({ timeout: 15_000 });
        await expect(book.locator('iframe').first()).toBeVisible();
        await expect(viewer.locator('[data-share-download]')).toHaveCount(0);

        const made = await admin.get(`api/v1/me/shares/${share.id}`);
        expect(((await made.json()) as { share: { downloadCount: number } }).share.downloadCount).toBe(0);
    });
});

test.describe('a pass that ended', () => {
    // The pictures asked without a pass answer 404, which the browser logs: the page opens the link again.
    test.use({ allowedErrors: /404/ });

    test('opens the link again when a picture no longer loads, and shows it', async ({ page }) => {
        const share = await makeShare({ path: 'Photos/Family' });

        await openAsGuest(page, share);
        await tapWhenSettled(page, page.locator('article[data-share-path="Picnic.jpg"] .info .item-link'));
        const viewer = page.locator('dialog.share-viewer');
        await expect(viewer.locator('.viewer-stage img')).toBeVisible();
        // The pass ends (as after 12 hours): the next picture answers 404 until the link is opened again.
        await page.context().clearCookies();
        const reopened = page.waitForRequest((sent) => sent.url().endsWith('api/v1/shared/open'));
        await viewer.getByRole('button', { name: 'Next file' }).tap();
        await reopened;
        await expect(viewer.locator('.viewer-stage img')).toBeVisible();
        await expect
            .poll(() => viewer.locator('.viewer-stage img').evaluate((img) => (img as HTMLImageElement).naturalWidth))
            .toBeGreaterThan(0);
        await expect(viewer.locator('.viewer-message')).toHaveCount(0);
    });
});

test('a share with a download limit says how many are left and offers Download all', async ({ page }) => {
    const share = await makeShare({ path: 'Photos/2024 Beach trip', downloadLimit: 3 });

    await openAsGuest(page, share);
    await expect(page.locator('[data-share-download-note]')).toContainText('3 more downloads');
    const zip = page.locator('[data-share-zip]');
    await expect(zip).toBeVisible();
    await expect(zip).toHaveAttribute('href', `api/v1/shared/${share.id}/zip`);
    await expect(zip).toBeInViewport();
});

test('a share of chosen items lists them in their order, folders first', async ({ page }) => {
    const share = await makeShare({ paths: ['Photos/Sunrise.jpg', 'Music', 'Documents/Trip diary.txt'] });

    await openAsGuest(page, share);
    await expect(page.getByRole('heading', { level: 1 })).toBeVisible();
    await page.locator('.share-folder').filter({ hasText: 'Music' }).tap();
    await expect(page.locator('.share-crumb.current')).toHaveText('Music');
    await expect(page.locator('[data-share-path$="Evening walk.mp3"]')).toBeVisible();
    await page.locator('button.share-crumb').first().tap();
    await expect(page.locator('article[data-share-path]')).toHaveCount(2);
});

test.describe('a link that ended', () => {
    // Opening it answers 404, which the browser logs: the page shows why instead.
    test.use({ allowedErrors: /404/ });

    test('shows the page saying there is nothing at the link', async ({ page }) => {
        const share = await makeShare({ path: 'Photos/Sunrise.jpg' });
        const ended = await admin.delete(`api/v1/me/shares/${share.id}`);
        expect(ended.ok(), await ended.text()).toBe(true);

        await openAsGuest(page, share);

        await expect(page.locator('[data-share-gone]')).toContainText('Nothing to show at this link');
    });
});

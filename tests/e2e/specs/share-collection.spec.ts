// A public link to a collection (A3.3, agents/docs/features/collections.md): made with Share… at the top of the
// collection's page, opened by a guest in a browser of its own, who sees the collection's name and its files in its
// order, and sees the collection as it is at each visit. On every device. The guest opens from an address of its own
// (`X-Forwarded-For`): the share routes' limits per address would otherwise join the tests of every worker.
import { request, type APIRequestContext, type Page } from '@playwright/test';
import { auth, baseURL } from '../paths';
import { expect, test } from '../fixtures/test';
import { tapWhenSettled } from '../fixtures/touch';

let admin: APIRequestContext;

test.beforeAll(async () => {
    admin = await request.newContext({
        baseURL,
        storageState: auth('admin'),
        extraHTTPHeaders: { 'X-SFE-Request': '1' },
    });
    // Public links are off until an administrator turns them on for the space.
    const on = await admin.patch('api/v1/settings?level=tenant', { data: { values: { 'shares.enabled': true } } });
    expect(on.ok(), await on.text()).toBe(true);
});

test.afterAll(async () => {
    await admin.dispose();
});

/** The names of the guest page's files, in their order. */
async function guestOrder(page: Page): Promise<string[]> {
    return page.locator('article[data-share-path] .item-name').allTextContents();
}

test('@smoke a collection shared with a link shows its files in its order, as the collection is now', async ({
    page,
    browser,
    scratch,
}) => {
    test.slow();
    const name = `Link album ${test.info().project.name} ${test.info().parallelIndex}-${Date.now()}`;
    const made = await admin.post('api/v1/collections', {
        data: { name, paths: [`${scratch}/C.jpg`, `${scratch}/A.jpg`, `${scratch}/B.jpg`] },
    });
    expect(made.status(), await made.text()).toBe(201);
    const id = ((await made.json()) as { id: number }).id;

    await page.goto(`./?col=${id}`);
    await expect(page.locator('.collection-name')).toHaveText(name);
    await tapWhenSettled(page, page.locator('[data-collection-link]'));
    const dialog = page.locator('dialog.share-dialog[open]');
    await expect(dialog.locator('h2')).toHaveText(`Share “${name}”`);
    await expect(dialog.locator('[data-share-collection]')).toBeVisible();
    await dialog.locator('[data-share-save]').tap();
    const address = dialog.locator('[data-share-address]');
    await expect(address).toHaveValue(/\/share#[\w-]{43}$/);
    const link = await address.inputValue();
    await dialog.locator('[data-share-close]').tap();

    const guest = await browser.newContext({
        extraHTTPHeaders: { 'X-Forwarded-For': `10.91.${process.pid % 250}.${test.info().parallelIndex + 1}` },
    });
    const guestPage = await guest.newPage();
    try {
        await guestPage.goto(link);
        await expect(guestPage.getByRole('heading', { name, level: 1 })).toBeVisible();
        await expect.poll(() => guestOrder(guestPage)).toEqual(['C.jpg', 'A.jpg', 'B.jpg']);
        // No folder of the library is named on the page.
        await expect(guestPage.locator('body')).not.toContainText(scratch);
        await tapWhenSettled(
            guestPage,
            guestPage.locator('article[data-share-path]').first().locator('.info .item-link'),
        );
        const viewer = guestPage.locator('dialog.share-viewer');
        await expect(viewer.locator('.viewer-title strong')).toHaveText('C.jpg');
        await viewer.getByRole('button', { name: 'Next file' }).tap();
        await expect(viewer.locator('.viewer-title strong')).toHaveText('A.jpg');

        const removed = await admin.post(`api/v1/collections/${id}/items/remove`, {
            data: { paths: [`${scratch}/A.jpg`] },
        });
        expect(removed.ok(), await removed.text()).toBe(true);
        await guestPage.reload();
        await expect.poll(() => guestOrder(guestPage)).toEqual(['C.jpg', 'B.jpg']);

        const deleted = await admin.delete(`api/v1/collections/${id}`);
        expect(deleted.ok(), await deleted.text()).toBe(true);
        await guestPage.reload();
        await expect(guestPage.locator('[data-share-gone]')).toBeVisible();
    } finally {
        await guest.close();
    }
});

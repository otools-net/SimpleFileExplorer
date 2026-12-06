// The owner's side of public links (agents/docs/features/public-shares.md, step A1.4): the share dialog from an
// item's menu (a sheet on phones), the link opened by a guest in a browser of its own, then ended from My account.
// The guest opens from an address of its own (`X-Forwarded-For`): the share routes' limits per address would
// otherwise join the tests of every worker.
import { request, type APIRequestContext, type Page } from '@playwright/test';
import { auth, baseURL } from '../paths';
import { expect, isSheetWidth, item, openFolder, test } from '../fixtures/test';
import { expectFitsScreen, expectNoZoomOnFocus, expectTapTargets } from '../fixtures/layout';
import { tapWhenSettled } from '../fixtures/touch';

const sheet = (page: Page) => page.locator('dialog.share-dialog[open]');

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

test('@smoke a link made from the item menu opens for a guest, and stops once ended', async ({
    page,
    browser,
    scratch,
}) => {
    // Two browsers, the owner's and the guest's: under the full run's load WebKit took more than the usual minute.
    test.slow();
    await openFolder(page, scratch);
    await tapWhenSettled(page, item(page, `${scratch}/A.jpg`).locator('.item-menu-button'));
    await page.locator('.item-menu[role="menu"] [data-entry="share"]').tap();
    const dialog = sheet(page);
    await expect(dialog).toBeVisible();
    await expect(dialog.locator('h2')).toHaveText('Share “A.jpg”');
    await expect(dialog.locator('[data-share-expiry]')).toHaveValue('30');
    if (isSheetWidth(page)) {
        // A sheet at the bottom of the screen, its fields not zooming on iOS, its buttons big enough for a finger.
        await expectFitsScreen(page);
        await expectNoZoomOnFocus(page, 'dialog.share-dialog[open] :is(input:not([type=checkbox]), select)');
        await expectTapTargets(page, 'dialog.share-dialog[open]');
    }
    const title = `Scratch ${test.info().parallelIndex}-${Date.now()}`;
    await dialog.locator('[data-share-label]').fill(title);
    await dialog.locator('[data-share-save]').tap();

    const address = dialog.locator('[data-share-address]');
    await expect(address).toHaveValue(/\/share#[\w-]{43}$/);
    await expect(dialog.locator('[data-share-qr]')).toBeVisible();
    const link = await address.inputValue();
    await dialog.locator('[data-share-close]').tap();
    await expect(dialog).toBeHidden();

    const guest = await browser.newContext({
        extraHTTPHeaders: { 'X-Forwarded-For': `10.90.${process.pid % 250}.${test.info().parallelIndex + 1}` },
    });
    const guestPage = await guest.newPage();
    try {
        await guestPage.goto(link);
        // A link to one file shows it at once.
        const viewer = guestPage.locator('dialog.share-viewer');
        await expect(viewer.locator('.viewer-title strong')).toHaveText('A.jpg');

        await page.goto('./admin?section=account&page=links');
        const row = page.locator('[data-share-row]', { hasText: title });
        await expect(row).toContainText('Works until');
        page.once('dialog', (question) => void question.accept());
        await row.locator('[data-share-end]').tap();
        await expect(row).toContainText('Ended.');

        await guestPage.reload();
        await expect(guestPage.locator('[data-share-gone]')).toContainText('Nothing to show at this link');
    } finally {
        await guest.close();
    }
});

test('the public link settings show the setting turned on, and fit the screen', async ({ page }) => {
    await page.goto('./admin?section=access&page=shareSettings');
    const panel = page.locator('#settings-panel-shares');
    await expect(panel.getByRole('checkbox', { name: /Let accounts make public links/ })).toBeChecked();
    await expectFitsScreen(page);
    await expectTapTargets(page, '#settings-panel-shares');
});

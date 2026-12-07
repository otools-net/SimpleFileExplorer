// Administration › Background tasks › Webhooks (agents/docs/features/webhooks.md), on a computer and on phones: a
// webhook made in the sheet shows its secret once, a test message is listed under it, a new secret is shown again,
// and the webhook is deleted. The receiver's address is a placeholder: the messages may fail, the page lists them all
// the same. Each test's webhook carries its scratch folder's name, as other workers' webhooks share the page.
import path from 'node:path';
import { expect, test } from '../fixtures/test';
import { press } from '../fixtures/touch';

const page_ = './admin?section=tasks&page=webhooks';

test.describe('webhooks', () => {
    test.beforeEach(({ page }) => page.on('dialog', (dialog) => dialog.accept()));

    test('made in the sheet: secret once, a test listed, a new secret, deleted @desktop', async ({ page, scratch }) => {
        const name = `Hook ${path.basename(scratch)}`;
        await page.goto(page_);
        await press(page, page.getByRole('button', { name: 'New webhook' }));
        await page.locator('#webhook-name').fill(name);
        await page.locator('#webhook-url').fill('https://example.com/e2e-webhook');
        await press(page, page.locator('[data-event="sync.ended"] input'));
        await press(page, page.getByRole('button', { name: 'Save', exact: true }));

        const secret = page.locator('#webhook-secret');
        await expect(secret).toHaveValue(/^whsec_/);
        const first = await secret.inputValue();
        await press(page, page.getByRole('button', { name: 'Done', exact: true }));
        await expect(secret).toHaveCount(0);
        const row = page.locator('.webhook-row', { hasText: name });
        await expect(row).toContainText('https://example.com/e2e-webhook');
        await expect(row).toContainText('Files added, Scan ended, Task failed');
        await expect(row.locator('.access-badge')).toHaveText('On');

        await test.step('a test message is listed under it', async () => {
            await press(page, row.getByRole('button', { name: 'Send test' }));
            await expect(row.locator('.webhook-delivery').first()).toContainText('Test');
        });

        await test.step('a new secret is shown once more, different', async () => {
            await press(page, row.getByRole('button', { name: 'Make a new secret' }));
            await expect(secret).toHaveValue(/^whsec_/);
            expect(await secret.inputValue()).not.toBe(first);
            await press(page, page.getByRole('button', { name: 'Done', exact: true }));
        });

        await test.step('deleted', async () => {
            await press(page, row.getByRole('button', { name: 'Delete' }));
            await expect(row).toHaveCount(0);
        });
    });

    test.describe('refused', () => {
        // The browser logs the server's 400 refusal, which the page shows.
        test.use({ allowedErrors: /status of 400 .*\/api\/v1\/webhooks$/ });

        test('an address the server may not call is refused with its reason', async ({ page }) => {
            await page.goto(page_);
            await press(page, page.getByRole('button', { name: 'New webhook' }));
            await page.locator('#webhook-url').fill('https://127.0.0.1/hook');
            await press(page, page.getByRole('button', { name: 'Save', exact: true }));
            await expect(page.locator('.webhook-form .form-error')).toContainText("server's own computer");
        });
    });
});

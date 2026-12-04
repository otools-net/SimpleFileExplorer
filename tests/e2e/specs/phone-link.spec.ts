// "Open on your phone…" of the ⋮ menu on a phone (agents/docs/features/qr-code.md): its sheet opens, fits the
// screen and closes. The test server is opened at localhost, which another phone can't reach: the sheet says so
// instead of drawing a code (the code itself is checked by the client's unit tests).
import { expect, openFolder, test } from '../fixtures/test';
import { expectFitsScreen, expectTapTargets } from '../fixtures/layout';

test.describe('open on your phone', () => {
    test('the ⋮ entry opens a sheet that explains a localhost address, and closes', async ({ page }) => {
        await openFolder(page, 'Photos');
        await page.getByRole('button', { name: 'More', exact: true }).tap();
        const entry = page.locator('sfe-main-menu #menu').getByRole('menuitem', { name: 'Open on your phone…' });
        await entry.tap();

        const sheet = page.locator('dialog.phone-link-sheet[open]');
        await expect(sheet).toBeVisible();
        await expect(sheet).toContainText('localhost');
        await expect(sheet.locator('img.phone-link-code')).toHaveCount(0);
        await expectFitsScreen(page);
        await expectTapTargets(page, 'dialog.phone-link-sheet');

        await sheet.getByRole('button', { name: 'Close', exact: true }).last().tap();
        await expect(sheet).toBeHidden();
        expect(new URL(page.url()).searchParams.get('path')).toBe('Photos');
    });
});

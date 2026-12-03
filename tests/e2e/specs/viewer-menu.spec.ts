// The item menu of the file shown in the viewer, on a phone: its ⋮ has the listing's entries (rename, delete...), their
// dialogs open above the viewer, and the viewer follows the file (agents/docs/features/viewer-follow.md).
import type { Page } from '@playwright/test';
import { expect, item, openFolder, test } from '../fixtures/test';
import { tapWhenSettled } from '../fixtures/touch';

const viewer = (page: Page) => page.locator('dialog.viewer[open]');
const title = (page: Page) => viewer(page).locator('.viewer-title strong');
const sheet = (page: Page) => page.locator('dialog.sheet[open]');

/** Opens the file `name` of the scratch folder in the viewer, then its ⋮, and taps the entry `entry`. */
async function fromViewerMenu(page: Page, scratch: string, name: string, entry: string): Promise<void> {
    await openFolder(page, scratch);
    await tapWhenSettled(page, item(page, `${scratch}/${name}`).locator('.item-link').first());
    await expect(title(page)).toHaveText(name);
    await viewer(page).locator('.viewer-menu-button').tap();
    await page.locator(`.item-menu[role="menu"] [data-entry="${entry}"]`).tap();
    await expect(sheet(page)).toBeVisible();
}

test.describe('viewer menu', () => {
    test('rename the picture shown: the viewer shows it under its new name', async ({ page, scratch }) => {
        await fromViewerMenu(page, scratch, 'A.jpg', 'rename');
        const name = sheet(page).getByRole('textbox');
        await expect(name).toBeFocused();
        await name.fill('Renamed.jpg');
        await name.press('Enter');

        await expect(sheet(page)).toHaveCount(0);
        await expect(title(page)).toHaveText('Renamed.jpg');
        await expect(viewer(page).locator('.viewer-stage img')).toHaveAttribute('src', /Renamed\.jpg/);
    });

    test('delete the picture shown: the viewer goes on with the next one', async ({ page, scratch }) => {
        await fromViewerMenu(page, scratch, 'A.jpg', 'delete');
        await sheet(page).getByRole('button', { name: 'Delete', exact: true }).tap();

        await expect(sheet(page)).toHaveCount(0);
        await expect(title(page)).toHaveText('B.jpg');
        await page.keyboard.press('Escape');
        await expect(item(page, `${scratch}/A.jpg`)).toHaveCount(0);
    });
});

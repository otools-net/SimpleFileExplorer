// The list of keys (?) and the command palette (Ctrl+K): agents/docs/features/command-palette.md. Keys are tried on
// the desktop; phones open both from the ⋮ menu.
import { expect, item, openFolder, test } from '../fixtures/test';
import { expectFitsScreen, expectTapTargets } from '../fixtures/layout';

const sheet = '.key-sheet[open]';
const palette = 'dialog.command-palette[open]';

test.describe('@desktop-only keys', () => {
    test('? lists the keys of the folder, then those of the viewer instead', async ({ page }) => {
        await openFolder(page, 'Photos/2025 Mountains');
        await page.keyboard.press('Shift+Slash');
        const groups = page.locator(`${sheet} [data-area]`);
        // The folder's keys, the folder tree's (the sidebar's), then those of every page.
        await expect(groups).toHaveCount(3);
        await expect(groups.first()).toHaveAttribute('data-area', 'listing');
        await expect(groups.nth(1)).toHaveAttribute('data-area', 'tree');
        await page.keyboard.press('Escape');
        await expect(page.locator(sheet)).toHaveCount(0);

        await item(page, 'Photos/2025 Mountains/Summit.jpg').locator('a').first().click(); // mouse: desktop only
        await expect(page.locator('dialog.viewer[open]')).toBeVisible();
        await page.keyboard.press('Shift+Slash');
        await expect(groups.first()).toHaveAttribute('data-area', 'viewer');
        await expect(page.locator(`${sheet} [data-area=listing]`)).toHaveCount(0);
        await expect(page.locator(`${sheet} [data-area=tree]`)).toHaveCount(0);
        await page.keyboard.press('Escape');
        await expect(page.locator(sheet)).toHaveCount(0);
        await expect(page.locator('dialog.viewer[open]')).toBeVisible();
    });

    test('Ctrl+K finds a folder of the index by its name and opens it', async ({ page }) => {
        await openFolder(page, 'Documents');
        await page.keyboard.press('Control+k');
        await expect(page.locator(`${palette} .command-palette-box`)).toBeFocused();
        await page.keyboard.type('mountains');
        const found = page.locator(`${palette} .command-palette-line[data-kind=found]`);
        await expect(found.first()).toContainText('2025 Mountains');

        await found.first().click(); // mouse: desktop only

        await expect(page.locator(palette)).toHaveCount(0);
        await expect(item(page, 'Photos/2025 Mountains/Summit.jpg')).toBeVisible();
    });

    test('Ctrl+K runs an action of the folder with the keyboard', async ({ page, scratch }) => {
        await openFolder(page, scratch);
        await page.keyboard.press('Control+k');
        await expect(page.locator(`${palette} .command-palette-box`)).toBeFocused();
        await page.keyboard.type('new folder');
        await expect(page.locator(`${palette} [aria-selected=true]`)).toContainText('New folder');

        await page.keyboard.press('Enter');

        await expect(page.locator('.name-dialog[open]')).toBeVisible();
        await page.keyboard.press('Escape');
    });
});

test.describe('command palette on a phone', () => {
    test('the ⋮ menu opens the palette and the list of keys', async ({ page }) => {
        await openFolder(page, 'Photos');
        const more = page.getByRole('button', { name: 'More', exact: true });
        const menu = page.locator('sfe-main-menu #menu');
        await more.tap();
        await menu.getByRole('menuitem', { name: 'Command palette…' }).tap();

        await expect(page.locator(palette)).toBeVisible();
        await expect(page.locator(`${palette} .command-palette-line`).first()).toBeVisible();
        await expectFitsScreen(page);
        await page.locator(`${palette} .command-palette-box`).fill('2025');
        await expect(page.locator(`${palette} .command-palette-line[data-kind=search]`)).toContainText('2025');
        await page.keyboard.press('Escape');
        await expect(page.locator(palette)).toHaveCount(0);

        await more.tap();
        await menu.getByRole('menuitem', { name: 'Keyboard shortcuts' }).tap();
        await expect(page.locator(sheet)).toBeVisible();
        await expectTapTargets(page, sheet);
        await page.locator(sheet).getByRole('button', { name: 'Close', exact: true }).first().tap();
        await expect(page.locator(sheet)).toHaveCount(0);
    });
});

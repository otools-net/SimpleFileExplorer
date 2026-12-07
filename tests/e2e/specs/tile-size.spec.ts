// The tile size slider and the grid's square tiles (agents/docs/features/tile-size.md, grid-shapes.md): in the top
// bar on a computer, in the ⋮ menu on a phone; both kept by the browser.
import type { Page } from '@playwright/test';
import { expect, openFolder, test } from '../fixtures/test';

const FOLDER = 'Photos/2025 Mountains';
const firstTile = (page: Page) => page.locator('sfe-listing .files > [data-path]').first();

/** Sets a range input's value as a user's drag does: the `input` event the app listens to. */
async function slide(page: Page, slider: string, value: number): Promise<void> {
    await page.locator(slider).evaluate((input: HTMLInputElement, value) => {
        input.value = String(value);
        input.dispatchEvent(new Event('input', { bubbles: true }));
    }, value);
}

test.describe('@desktop-only tile size', () => {
    test('the slider makes the tiles larger, and the browser keeps the size and the square tiles', async ({ page }) => {
        await page.setViewportSize({ width: 1400, height: 900 });
        await openFolder(page, FOLDER);
        const slider = 'sfe-tile-size.in-topbar input[type="range"]';
        await expect(page.locator(slider)).toBeVisible();
        const before = (await firstTile(page).boundingBox())!.height;

        await slide(page, slider, 200);
        await expect.poll(async () => (await firstTile(page).boundingBox())!.height).toBeGreaterThan(before * 1.5);

        await page.locator('sfe-tile-size.in-topbar button').click(); // mouse: the slider is in the desktop's top bar
        await expect(page.locator('sfe-listing .files')).toHaveClass(/squares/);
        const square = (await firstTile(page).locator('.preview').boundingBox())!;
        expect(Math.abs(square.width - square.height)).toBeLessThan(2);

        await page.reload();
        await expect(firstTile(page)).toBeVisible();
        await expect(page.locator(slider)).toHaveValue('200');
        await expect(page.locator('sfe-listing .files')).toHaveClass(/squares/);
        await page.locator('sfe-tile-size.in-topbar button').click(); // mouse: the slider is in the desktop's top bar
        await expect(page.locator('sfe-listing .files')).not.toHaveClass(/squares/);
    });

    test('the list layout has no slider', async ({ page }) => {
        await page.setViewportSize({ width: 1400, height: 900 });
        await openFolder(page, FOLDER);
        await page.getByRole('button', { name: 'List', exact: true }).click(); // mouse: desktop only
        await expect(page.locator('sfe-tile-size.in-topbar')).toHaveCount(0);
    });
});

test('on a phone, the slider is in the ⋮ menu and sizes the tiles', async ({ page }) => {
    await openFolder(page, FOLDER);
    await expect(page.locator('sfe-tile-size.in-topbar')).toBeHidden();
    const before = (await firstTile(page).boundingBox())!.width;
    await page.locator('sfe-main-menu > button').tap();
    const slider = 'sfe-tile-size.in-menu input[type="range"]';
    await expect(page.locator(slider)).toBeVisible();

    await slide(page, slider, 60);
    await expect.poll(async () => (await firstTile(page).boundingBox())!.width).toBeLessThan(before);
});

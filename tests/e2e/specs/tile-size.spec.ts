// The tile size slider and the grid's square tiles (agents/docs/features/tile-size.md, grid-shapes.md): in the top
// bar's View panel; both kept by the browser.
import type { Page } from '@playwright/test';
import { expect, openFolder, test } from '../fixtures/test';

const FOLDER = 'Photos/2025 Mountains';
const firstTile = (page: Page) => page.locator('sfe-listing .files > [data-path]').first();
const SLIDER = 'sfe-tile-size.in-panel input[type="range"]';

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
        await page.locator('.view-button').click(); // mouse: desktop only
        await expect(page.locator(SLIDER)).toBeVisible();
        const before = (await firstTile(page).boundingBox())!.height;

        await slide(page, SLIDER, 200);
        await expect.poll(async () => (await firstTile(page).boundingBox())!.height).toBeGreaterThan(before * 1.5);

        await page.locator('sfe-tile-size.in-panel button').click(); // mouse: desktop only
        await expect(page.locator('sfe-listing .files')).toHaveClass(/squares/);
        const square = (await firstTile(page).locator('.preview').boundingBox())!;
        expect(Math.abs(square.width - square.height)).toBeLessThan(2);

        await page.reload();
        await expect(firstTile(page)).toBeVisible();
        await page.locator('.view-button').click(); // mouse: desktop only
        await expect(page.locator(SLIDER)).toHaveValue('200');
        await expect(page.locator('sfe-listing .files')).toHaveClass(/squares/);
        await page.locator('sfe-tile-size.in-panel button').click(); // mouse: desktop only
        await expect(page.locator('sfe-listing .files')).not.toHaveClass(/squares/);
    });

    test('the list layout has no slider', async ({ page }) => {
        await page.setViewportSize({ width: 1400, height: 900 });
        await openFolder(page, FOLDER);
        await page.locator('.view-button').click(); // mouse: desktop only
        await page.locator('.view-layout[data-view="list"]').click(); // mouse: desktop only
        await expect(page.locator('sfe-tile-size')).toHaveCount(0);
    });
});

test('on a phone, the slider is in the View panel and sizes the tiles', async ({ page }) => {
    await openFolder(page, FOLDER);
    const before = (await firstTile(page).boundingBox())!.width;
    await page.locator('.view-button').tap();
    await expect(page.locator(SLIDER)).toBeVisible();

    await slide(page, SLIDER, 60);
    await expect.poll(async () => (await firstTile(page).boundingBox())!.width).toBeLessThan(before);
});

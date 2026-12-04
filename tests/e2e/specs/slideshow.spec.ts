// The slideshow on a phone: started from the viewer's ⋮, it steps on after its interval, a tap on the picture pauses
// it, a swipe still steps (agents/docs/features/slideshow.md). The page's clock is installed so that the interval
// passes at once (`runFor`).
import type { Page } from '@playwright/test';
import { expect, item, openFolder, test } from '../fixtures/test';
import { needsTouchGestures, swipe, tapWhenSettled } from '../fixtures/touch';

const FOLDER = 'Photos/2025 Mountains';
const viewer = (page: Page) => page.locator('dialog.viewer[open]');
const title = (page: Page) => viewer(page).locator('.viewer-title strong');
const bar = (page: Page) => viewer(page).locator('sfe-slideshow');

/** Opens "Blue hour.jpg" in the viewer and starts the slideshow from its ⋮ menu. */
async function startSlideshow(page: Page): Promise<void> {
    await page.clock.install();
    await openFolder(page, FOLDER);
    await tapWhenSettled(page, item(page, `${FOLDER}/Blue hour.jpg`).locator('.item-link').first());
    await expect(title(page)).toHaveText('Blue hour.jpg');
    await viewer(page).locator('.viewer-menu-button').tap();
    await page.locator('.item-menu[role="menu"] [data-entry="slideshow"]').tap();
    await expect(bar(page).getByRole('button', { name: 'Pause' })).toBeVisible();
}

/** A tap on the middle of the picture shown. */
async function tapPicture(page: Page): Promise<void> {
    const stage = (await viewer(page).locator('.viewer-stage').boundingBox())!;
    await page.touchscreen.tap(stage.x + stage.width / 2, stage.y + stage.height / 2);
}

test.describe('slideshow', () => {
    // Each file shown is recorded in the account's recent files: these tests, run at once by one account, made the
    // server's RecentFileService.RecordAsync fail with a DbUpdateConcurrencyException (500), a race of the server
    // reported with the slideshow (2026-12-04), not something the slideshow does wrong.
    test.use({ allowedErrors: /api\/v1\/me\/recent-files/ });

    test('starts from the menu and shows the next picture after the interval', async ({ page }) => {
        await startSlideshow(page);

        await page.clock.runFor(5_500);

        await expect(title(page)).toHaveText('Forest trail.jpg');
        // Its bar hid while it played (as a video's controls do); a tap on the picture pauses it and shows the bar.
        await expect(bar(page)).not.toHaveClass(/controls-visible/);
        await tapPicture(page);
        await expect(bar(page)).toHaveClass(/controls-visible/);
    });

    test('a tap on the picture pauses it, and the next tap plays on', async ({ page }) => {
        await startSlideshow(page);

        await tapPicture(page);
        await expect(bar(page).getByRole('button', { name: 'Play' })).toBeVisible();
        await page.clock.runFor(30_000);
        await expect(title(page)).toHaveText('Blue hour.jpg');

        await tapPicture(page);
        await expect(bar(page).getByRole('button', { name: 'Pause' })).toBeVisible();
        await page.clock.runFor(5_500);
        await expect(title(page)).toHaveText('Forest trail.jpg');
        // The bar stays on a pause, and the layout check sees it.
        await tapPicture(page);
        await expect(bar(page).getByRole('button', { name: 'Play' })).toBeVisible();
    });

    test('a swipe steps through the pictures, and the slideshow goes on', async ({ page, browserName }) => {
        needsTouchGestures(browserName);
        await startSlideshow(page);
        const stage = (await viewer(page).locator('.viewer-stage').boundingBox())!;
        const y = stage.y + stage.height / 2;

        await swipe(page, { x: stage.x + stage.width * 0.8, y }, { x: stage.x + stage.width * 0.2, y }, 200);

        await expect(title(page)).toHaveText('Forest trail.jpg');
        await page.clock.runFor(5_500);
        await expect(title(page)).toHaveText('Starry sky.jpg');
    });

    test('the stop button ends it, and the viewer stays on the picture', async ({ page }) => {
        await startSlideshow(page);

        await bar(page).getByRole('button', { name: 'Stop the slideshow' }).tap();

        await expect(bar(page)).toHaveCount(0);
        await expect(title(page)).toHaveText('Blue hour.jpg');
        await page.clock.runFor(10_000);
        await expect(title(page)).toHaveText('Blue hour.jpg');
    });
});

// The details panel (agents/docs/features/details-panel.md): on a computer, I opens it on the right of the listing; it
// shows the folder listed, then follows the selection (one item, several), rates and tags a file in place, keeps its
// width when its edge is dragged, stays beside the timeline and the viewer, and closes. Phones have no panel.
import type { Page } from '@playwright/test';
import { expect, item, openFolder, test } from '../fixtures/test';

const panel = (page: Page) => page.locator('aside.details-panel');
const headers = { 'X-SFE-Request': '1' };

/** A tag of this test's own, made through the API. */
async function newTag(page: Page): Promise<string> {
    const info = test.info();
    const name = `Details ${info.project.name} ${info.repeatEachIndex} ${info.retry}`;
    const created = await page.request.post('api/v1/tags', { data: { name }, headers });
    expect(created.ok(), await created.text()).toBe(true);
    return name;
}

/** Selects the item by its box (shown on hover with a mouse). */
async function select(page: Page, path: string): Promise<void> {
    await item(page, path).hover(); // mouse: the panel is the desktop's
    await item(page, path).locator('.select-box').click(); // mouse: the panel is the desktop's
}

test.describe('@desktop-only details panel', () => {
    test('follows the selection, rates and tags in place, and keeps its width', async ({ page, scratch }) => {
        await openFolder(page, scratch);
        // The panel's switch is in the top bar's View panel.
        const toggle = page.locator('input.details-toggle');
        const viewButton = page.locator('.view-button');
        await viewButton.click(); // mouse: the panel is the desktop's
        await expect(toggle).not.toBeChecked();
        await viewButton.click(); // mouse: the panel is the desktop's
        const listing = page.locator('main.page');
        const before = (await listing.boundingBox())!.width;

        await page.keyboard.press('i');
        await expect(panel(page)).toBeVisible();
        await viewButton.click(); // mouse: the panel is the desktop's
        await expect(toggle).toBeChecked();
        await viewButton.click(); // mouse: the panel is the desktop's
        await expect(panel(page).locator('.details-title')).toHaveText(scratch.split('/').pop()!);
        expect((await listing.boundingBox())!.width).toBeLessThan(before);

        // One file: its details, then the heart, the stars and a tag changed in place.
        const photo = `${scratch}/A.jpg`;
        await select(page, photo);
        await expect(panel(page).locator('.details-title')).toHaveText('A.jpg');
        await expect(panel(page).locator('.details-preview img')).toBeVisible();
        await expect(panel(page).locator('sfe-photo-details')).toBeVisible();
        const rated = page.waitForResponse((response) => response.url().includes('file-ratings'));
        await panel(page).locator('.rating-star').nth(3).click(); // mouse: the panel is the desktop's
        expect((await rated).ok()).toBe(true);
        await expect(panel(page).locator('.rating-star.on')).toHaveCount(4);
        await panel(page).locator('.favourite-button').click(); // mouse: the panel is the desktop's
        await expect(item(page, photo).locator('.favourite-button')).toHaveAttribute('aria-pressed', 'true');
        const tag = await newTag(page);
        const input = panel(page).getByRole('combobox', { name: 'Add a tag…' });
        await input.fill(tag.slice(0, 14));
        const option = panel(page).locator('.tag-options li[role=option]', { hasText: tag }).first();
        await option.click(); // mouse: the panel is the desktop's
        await expect(panel(page).locator('sfe-details-tags .tag-list sfe-tag-chip', { hasText: tag })).toBeVisible();
        await expect(item(page, photo).locator('sfe-item-tags')).toContainText(tag);

        // Several: a summary.
        await select(page, `${scratch}/B.jpg`);
        await select(page, `${scratch}/Inside`);
        await expect(panel(page).locator('.details-title')).toHaveText('3 items selected');
        await expect(panel(page)).toContainText('2 files and 1 folder');

        // The edge widens it, and the width stays after a reload.
        const edge = panel(page).locator('.details-resize');
        const box = (await edge.boundingBox())!;
        await page.mouse.move(box.x + box.width / 2, box.y + 200); // mouse: the panel is the desktop's
        await page.mouse.down(); // mouse: the panel is the desktop's
        await page.mouse.move(box.x - 80, box.y + 200, { steps: 4 }); // mouse: the panel is the desktop's
        await page.mouse.up(); // mouse: the panel is the desktop's
        const wider = (await panel(page).boundingBox())!.width;
        expect(wider).toBeGreaterThan(390);
        await openFolder(page, scratch);
        await expect(panel(page)).toBeVisible();
        expect(Math.abs((await panel(page).boundingBox())!.width - wider)).toBeLessThan(2);

        // Alt+Enter closes it.
        await page.keyboard.press('Alt+Enter');
        await expect(panel(page)).toHaveCount(0);
        expect(Math.abs((await listing.boundingBox())!.width - before)).toBeLessThan(2);
    });

    test('stays beside the viewer and the timeline', async ({ page, scratch }) => {
        await openFolder(page, scratch);
        await page.locator('.view-button').click(); // mouse: the panel is the desktop's
        await page.locator('input.details-toggle').click(); // mouse: the panel is the desktop's
        await page.locator('.view-button').click(); // mouse: the panel is the desktop's
        await expect(panel(page)).toBeVisible();
        const photo = `${scratch}/B.jpg`;

        await item(page, photo).locator('.item-link').first().click(); // mouse: the panel is the desktop's
        const viewer = page.locator('dialog.viewer[open]');
        await expect(viewer).toBeVisible();
        // I is not the panel's key in the viewer.
        await page.keyboard.press('i');
        await page.keyboard.press('Escape');
        await expect(viewer).toHaveCount(0);
        await expect(panel(page)).toBeVisible();

        await page.locator('.view-button').click(); // mouse: the panel is the desktop's
        await page.locator('.view-layout[data-view="timeline"]').click(); // mouse: the panel is the desktop's
        await page.locator('.view-button').click(); // mouse: the panel is the desktop's
        await expect(page.locator('sfe-timeline')).toBeVisible();
        await expect(panel(page)).toBeVisible();
        const timeline = (await page.locator('sfe-timeline').boundingBox())!;
        const aside = (await panel(page).boundingBox())!;
        expect(timeline.x + timeline.width).toBeLessThanOrEqual(aside.x + 1);
    });
});

test('phones have no details panel', async ({ page, scratch, isMobile }) => {
    test.skip(!isMobile, 'phones only');
    await openFolder(page, scratch);
    await expect(page.locator('input.details-toggle')).toHaveCount(0);
    await expect(panel(page)).toHaveCount(0);
});

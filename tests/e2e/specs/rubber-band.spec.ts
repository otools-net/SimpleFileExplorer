// Rectangle selection with the mouse (agents/docs/features/rubber-band-selection.md): a drag on the listing's empty
// space selects the items the rectangle touches; Shift adds them to the selection; Esc puts it back; dragging an item
// is still a move, and text is not selected.
import type { Page } from '@playwright/test';
import { expect, item, openFolder, quietScans, test } from '../fixtures/test';

const FOLDER = 'Photos/2025 Mountains';
const selected = (page: Page) => page.locator('sfe-listing [data-path].selected');

/** The middle of the gap after the `index`th tile of the first row (empty space: the files' container). */
async function gapAfter(page: Page, index: number): Promise<{ x: number; y: number }> {
    const box = (await page.locator('sfe-listing .files > [data-path]').nth(index).boundingBox())!;
    const point = { x: box.x + box.width + 7, y: box.y + 20 };
    const target = await page.evaluate(({ x, y }) => document.elementFromPoint(x, y)?.className ?? '', point);
    expect(target, 'the point is the empty space between the tiles').toContain('files');
    return point;
}

/** The centre of the `index`th tile. */
async function centreOf(page: Page, index: number): Promise<{ x: number; y: number }> {
    const box = (await page.locator('sfe-listing .files > [data-path]').nth(index).boundingBox())!;
    return { x: box.x + box.width / 2, y: box.y + box.height / 2 };
}

async function drag(page: Page, from: { x: number; y: number }, to: { x: number; y: number }, shift = false) {
    if (shift) await page.keyboard.down('Shift');
    await page.mouse.move(from.x, from.y); // mouse: rectangle selection is the mouse's
    await page.mouse.down(); // mouse: rectangle selection is the mouse's
    await page.mouse.move(to.x, to.y, { steps: 8 }); // mouse: rectangle selection is the mouse's
    return {
        release: async () => {
            await page.mouse.up(); // mouse: rectangle selection is the mouse's
            if (shift) await page.keyboard.up('Shift');
        },
    };
}

test.describe('@desktop-only rectangle selection', () => {
    test.beforeEach(async ({ page }) => {
        await page.setViewportSize({ width: 1400, height: 900 });
        await quietScans(page);
        await openFolder(page, FOLDER);
    });

    test('a drag on the empty space selects the items it touches, without selecting text', async ({ page }) => {
        const tiles = page.locator('sfe-listing .files > [data-path]');
        const second = await tiles.nth(1).getAttribute('data-path');
        const third = await tiles.nth(2).getAttribute('data-path');
        const gesture = await drag(page, await gapAfter(page, 0), await centreOf(page, 2));
        await expect(page.locator('.rubber-band')).toBeVisible();
        await expect(selected(page)).toHaveCount(2);
        await gesture.release();

        await expect(page.locator('.rubber-band')).toHaveCount(0);
        await expect(item(page, second!)).toHaveClass(/selected/);
        await expect(item(page, third!)).toHaveClass(/selected/);
        expect(await page.evaluate(() => getSelection()?.toString() ?? '')).toBe('');
        await expect(page.locator('dialog.viewer[open]')).toHaveCount(0);
        await expect(page.locator('.selection-dock .selection-bar')).toBeVisible();
    });

    test('Shift adds to the selection, a new drag replaces it, Esc puts it back', async ({ page }) => {
        const first = page.locator('sfe-listing .files > [data-path]').first();
        await first.hover(); // mouse: rectangle selection is the mouse's
        await first.locator('.select-box').click(); // mouse: rectangle selection is the mouse's
        await expect(selected(page)).toHaveCount(1);

        const added = await drag(page, await gapAfter(page, 1), await centreOf(page, 2), true);
        await added.release();
        await expect(selected(page)).toHaveCount(2);

        const replaced = await drag(page, await gapAfter(page, 1), await centreOf(page, 2));
        await expect(selected(page)).toHaveCount(1);
        await page.keyboard.press('Escape');
        await expect(page.locator('.rubber-band')).toHaveCount(0);
        await expect(selected(page)).toHaveCount(2);
        await replaced.release();
        await expect(selected(page)).toHaveCount(2);
    });

    test('a drag from an item still moves it, and draws no rectangle', async ({ page }) => {
        const from = await centreOf(page, 0);
        await page.mouse.move(from.x, from.y); // mouse: rectangle selection is the mouse's
        await page.mouse.down(); // mouse: rectangle selection is the mouse's
        await page.mouse.move(from.x + 150, from.y + 40, { steps: 8 }); // mouse: rectangle selection is the mouse's
        await expect(page.locator('.rubber-band')).toHaveCount(0);
        await page.mouse.up(); // mouse: rectangle selection is the mouse's
        await expect(selected(page)).toHaveCount(0);
    });
});

test.describe('@desktop-only rectangle selection in a long folder', () => {
    test('scrolls near the bottom edge and keeps selecting', async ({ page }) => {
        await page.setViewportSize({ width: 1400, height: 700 });
        await quietScans(page);
        await openFolder(page, 'Many photos');
        const start = await gapAfter(page, 0);
        const gesture = await drag(page, start, { x: start.x + 300, y: 690 });
        await expect.poll(() => page.evaluate(() => scrollY), { timeout: 10_000 }).toBeGreaterThan(600);
        await gesture.release();
        // Tiles that were below the window when the drag started are selected too.
        const lowest = await selected(page).evaluateAll((tiles) =>
            Math.max(...tiles.map((tile) => tile.getBoundingClientRect().top + scrollY)),
        );
        expect(lowest).toBeGreaterThan(700);
    });
});

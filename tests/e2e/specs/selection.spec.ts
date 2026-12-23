// Selecting on a phone: agents/docs/features/selection-and-keys.md.
import { expect, item, openFolder, test } from '../fixtures/test';
import { expectFitsScreen, expectNothingCut, expectTapTargets } from '../fixtures/layout';
import { holdAndSlide, longPress, needsTouchGestures, swipe } from '../fixtures/touch';
import { expectClearOfInsets, setSafeArea } from '../fixtures/viewport';

const bar = '.selection-dock .selection-bar';

test.describe('selection', () => {
    test('a long press selects, opens nothing and gives no browser menu (Android)', async ({ page, browserName }) => {
        needsTouchGestures(browserName);
        await openFolder(page, 'Photos/2025 Mountains');
        const tile = item(page, 'Photos/2025 Mountains/Summit.jpg');
        await longPress(page, tile);
        await expect(tile).toHaveClass(/selected/);
        await expect(page.locator('.item-menu[role="menu"]')).toBeHidden();
        await expect(page.locator('dialog.viewer[open]')).toHaveCount(0);
        expect(new URL(page.url()).searchParams.get('path')).toBe('Photos/2025 Mountains');
        expect(await page.evaluate(() => getSelection()?.toString() ?? '')).toBe('');
    });

    test('while selecting, a tap toggles files and folders instead of opening them', async ({ page }) => {
        await openFolder(page, 'Photos');
        const photo = item(page, 'Photos/Sunrise.jpg');
        const folder = item(page, 'Photos/Family');
        await photo.locator('.select-box').tap();
        await expect(photo).toHaveClass(/selected/);

        await folder.locator('a').first().tap();
        await expect(folder).toHaveClass(/selected/);
        expect(new URL(page.url()).searchParams.get('path')).toBe('Photos');
        await photo.locator('.item-link').first().tap();
        await expect(photo).not.toHaveClass(/selected/);
        await expect(page.locator('dialog.viewer[open]')).toHaveCount(0);
        await expect(page.locator('.selection-count-short, .selection-count').first()).toContainText('1');
    });

    test('select all and clear from the bar; its buttons fit and are big enough', async ({ page }) => {
        await openFolder(page, 'Photos/2025 Mountains');
        await item(page, 'Photos/2025 Mountains/Summit.jpg').locator('.select-box').tap();
        const dock = page.locator(bar);
        await expect(dock).toBeVisible();
        await expectFitsScreen(page);
        await expectNothingCut(page);
        await expectTapTargets(page, '.selection-dock');
        // Touch screens: buttons of 36 px at least (decided 2026-10-29; 30 with a mouse).
        const heights = await dock
            .locator(':scope > .selection-action:visible')
            .evaluateAll((buttons) => buttons.map((button) => button.getBoundingClientRect().height));
        expect(heights.length).toBeGreaterThan(1);
        for (const height of heights) expect(height).toBeGreaterThanOrEqual(36);

        // Select all is in the bar's "⋯".
        await dock.locator('.selection-more').tap();
        await page.locator('.item-menu[role="menu"] [data-entry="selectAll"]').tap();
        await expect(page.locator('sfe-listing .selected')).toHaveCount(6);
        await dock.getByRole('button', { name: 'Clear the selection' }).tap();
        await expect(page.locator('sfe-listing .selected')).toHaveCount(0);
        await expect(page.locator('.selection-dock')).toBeHidden();
    });

    test('the selection bar leaves the last row reachable', async ({ page }) => {
        await openFolder(page, 'Photos/2025 Mountains');
        await item(page, 'Photos/2025 Mountains/Summit.jpg').locator('.select-box').tap();
        await expect(page.locator(bar)).toBeVisible();
        await page.evaluate(() => window.scrollTo(0, document.documentElement.scrollHeight));
        await page.waitForTimeout(300);
        const last = page.locator('sfe-listing [data-path]').last();
        const lastBox = (await last.boundingBox())!;
        const barBox = (await page.locator(bar).boundingBox())!;
        expect(lastBox.y + lastBox.height, 'last item ends above the bar').toBeLessThanOrEqual(barBox.y + 1);
    });

    // Android Chrome hides its address bar when scrolling down and shows it again when scrolling up: the screen's
    // height changes and the bar must stay at the bottom.
    test('the selection bar stays at the bottom when the address bar comes and goes', async ({ page }) => {
        await openFolder(page, 'Photos/2025 Mountains');
        await item(page, 'Photos/2025 Mountains/Summit.jpg').locator('.select-box').tap();
        const dock = page.locator(bar);
        await expect(dock).toBeVisible();
        const size = page.viewportSize()!;
        for (const height of [size.height + 56, size.height]) {
            await page.setViewportSize({ width: size.width, height });
            await page.waitForTimeout(200);
            const box = (await dock.boundingBox())!;
            expect(height - (box.y + box.height), `gap under the bar at height ${height}`).toBeGreaterThanOrEqual(8);
            expect(height - (box.y + box.height)).toBeLessThanOrEqual(40);
        }
    });

    test('a long press then a slide selects the run of items under the finger', async ({ page, browserName }) => {
        needsTouchGestures(browserName);
        await openFolder(page, 'Photos/2025 Mountains');
        const tiles = page.locator('sfe-listing .files > [data-path]');
        const paths = await tiles.evaluateAll((all) => all.map((tile) => tile.getAttribute('data-path')!));
        await tiles.first().evaluate((tile) => tile.scrollIntoView({ block: 'center' }));
        await page.waitForTimeout(300);
        // The furthest of the next three tiles whose centre is on the screen, clear of the edges where the page
        // scrolls.
        const reach = await tiles.evaluateAll((all) => {
            const centres = all.slice(1, 4).map((tile) => {
                const box = tile.getBoundingClientRect();
                return { x: box.x + box.width / 2, y: box.y + box.height / 2 };
            });
            const shown = centres.filter((centre) => centre.y > 100 && centre.y < innerHeight - 70);
            return { index: centres.indexOf(shown[shown.length - 1]) + 1, centre: shown[shown.length - 1] };
        });
        const scrolled = await page.evaluate(() => scrollY);

        if (reach.index > 0) {
            await holdAndSlide(page, tiles.first(), reach.centre);
            const run = paths.slice(0, reach.index + 1);
            for (const path of run) await expect(item(page, path)).toHaveClass(/selected/);
            for (const path of paths.slice(reach.index + 1)) await expect(item(page, path)).not.toHaveClass(/selected/);
            await expect(page.locator('.selection-count-short, .selection-count').first()).toContainText(
                `${run.length}`,
            );
            expect(Math.abs((await page.evaluate(() => scrollY)) - scrolled), 'the page held still').toBeLessThan(40);
        } else {
            // One tile per screen (a phone turned sideways): the finger held at the bottom edge scrolls the page.
            const first = (await tiles.first().boundingBox())!;
            const edge = { x: first.x + first.width / 2, y: page.viewportSize()!.height - 12 };
            await holdAndSlide(page, tiles.first(), edge, 400, 10, 1200);
            await expect(item(page, paths[0])).toHaveClass(/selected/);
            await expect(item(page, paths[1])).toHaveClass(/selected/);
            expect(await page.evaluate(() => scrollY)).toBeGreaterThan(scrolled + 100);
        }
        await expect(page.locator('dialog.viewer[open]')).toHaveCount(0);
        await expect(page.locator('.item-menu[role="menu"]')).toBeHidden();
    });

    test('a swipe scrolls the listing and selects nothing', async ({ page, browserName }) => {
        needsTouchGestures(browserName);
        await openFolder(page, 'Many photos');
        const width = page.viewportSize()!.width;
        await swipe(page, { x: width / 2, y: 600 }, { x: width / 2, y: 150 }, 250);
        await page.waitForTimeout(400);
        expect(await page.evaluate(() => scrollY)).toBeGreaterThan(200);
        await expect(page.locator('sfe-listing .selected')).toHaveCount(0);
        await expect(page.locator('dialog.viewer[open]')).toHaveCount(0);
    });
});

// An iPhone's home indicator under the selection bar (`env(safe-area-inset-bottom)`): emulated on Chromium.
test('the selection bar keeps clear of the home indicator', async ({ page }) => {
    await setSafeArea(page);
    await openFolder(page, 'Photos/2025 Mountains');
    await item(page, 'Photos/2025 Mountains/Summit.jpg').locator('.select-box').tap();
    await expect(page.locator(bar)).toBeVisible();
    await expectClearOfInsets(page, '.selection-dock');
});

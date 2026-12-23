// The listing on a phone: what is on screen stays where it is while it settles.
import { closeMenu, expect, item, openFolder, test } from '../fixtures/test';
import { expectFitsScreen, expectTapTargets } from '../fixtures/layout';
import { watchBoxes } from '../fixtures/steady';
import type { Page } from '@playwright/test';
import fs from 'node:fs';
import { auth } from '../paths';

type ScanStatus = Record<string, unknown>;

/**
 * The page's scan status held until `release()`, then answered as `answer` makes it of the server's: the test chooses
 * when the status comes (after the listing, as under load) and which scan it tells of. Other tests start scans on the
 * shared server (their Scratch folders); the panels of these would come in or shrink at random times.
 */
async function holdScanStatus(page: Page, answer: (status: ScanStatus) => ScanStatus): Promise<() => void> {
    let release!: () => void;
    const released = new Promise<void>((resolve) => (release = resolve));
    await page.route(/\/api\/v1\/scan(\?.*)?$/, async (route) => {
        if (route.request().method() !== 'GET') return route.fallback();
        const response = await route.fetch();
        await released;
        await route.fulfill({ response, json: answer(await response.json()) });
    });
    return release;
}

/** When the setup's scan started: its result is dismissed in the saved browser state, so its panel never shows. */
function setupScanStartedAt(): string | undefined {
    const state = JSON.parse(fs.readFileSync(auth('admin'), 'utf8')) as {
        origins: { localStorage: { name: string; value: string }[] }[];
    };
    const saved = state.origins.flatMap((origin) => origin.localStorage);
    return saved.find((entry) => entry.name === 'sfe.scan.dismissed')?.value;
}

/**
 * Opens `folder` and waits until the tiles on screen have their previews' shapes: each preview loaded (those below
 * the screen load when scrolled to), then the row height worked out from them a frame later (`ratioGuess`), which
 * packs the rows again. Tiles change size until then (the first test checks that the one under a finger stays put).
 */
async function openFolderShaped(page: Page, folder: string): Promise<void> {
    await openFolder(page, folder);
    await expect
        .poll(() =>
            page.evaluate(() =>
                [...document.querySelectorAll<HTMLImageElement>('sfe-listing [data-path] img')]
                    .filter((image) => {
                        const box = image.getBoundingClientRect();
                        return box.bottom > 0 && box.top < innerHeight;
                    })
                    .every((image) => image.complete),
            ),
        )
        .toBe(true);
    // The row height follows on the next frame.
    await page.evaluate(() => new Promise((resolve) => requestAnimationFrame(() => requestAnimationFrame(resolve))));
}

test.describe('listing', () => {
    // Tiles take their preview's shape once it loads (the placeholder's is a guess): rows above the screen change
    // height. The tile under the finger must not move meanwhile, or a tap lands on another item (seen on WebKit in
    // reported.spec.ts: the ⋮ tapped, the click on something else, no menu).
    test('a tile on screen stays put while the previews around it load', async ({ page }) => {
        await openFolder(page, 'Many photos');
        const tile = item(page, 'Many photos/Photo 040.jpg');
        await tile.scrollIntoViewIfNeeded();
        await expect(tile).toBeVisible();
        const watch = await watchBoxes(page, { 'Photo 040': `sfe-listing [data-path="Many photos/Photo 040.jpg"]` });
        await watch.expectSteady(3000, 2);
    });

    // What comes in above the listing after it is shown (the scan panel's last result, read after the listing) pushes
    // every item down: a tap aimed at one lands on another. The status comes after the listing on purpose, and tells
    // of the setup's scan, whose result was dismissed: no panel.
    test('the listing does not move once shown', async ({ page }) => {
        const startedAt = setupScanStartedAt();
        const release = await holdScanStatus(page, (status) => ({ ...status, state: 'completed', startedAt }));
        await openFolderShaped(page, 'Photos/2025 Mountains');
        const watch = await watchBoxes(page, { 'first tile': 'sfe-listing [data-path]' });
        release();
        await watch.expectSteady(2500, 2);
    });

    // The page reads the scan status when it opens; under load the answer came after the listing, and the panel of a
    // scan running elsewhere pushed the listing down for a frame (landscape: 72 px) before the page scrolled by as
    // much: a tap at that moment landed on another item.
    test("a scan's status read after the listing: its panel comes in, the listing stays put", async ({ page }) => {
        const startedAt = new Date().toISOString();
        const release = await holdScanStatus(page, (status) => ({
            ...status,
            state: 'running',
            startedAt,
            path: 'Elsewhere',
        }));
        await openFolderShaped(page, 'Photos/2025 Mountains');
        const watch = await watchBoxes(page, { 'first tile': 'sfe-listing [data-path]' });
        release();
        await expect(page.locator('sfe-scan-panel')).toBeVisible();
        await watch.expectSteady(600, 2);
    });

    // A scan started elsewhere (another user, a copy or an extraction indexing its folder) is found by the page's poll
    // (every 30 s): its panel comes in under the top bar. It pushed the listing down by its height, and a long press
    // under way landed on the folder instead of the photo (selection.spec.ts, under the full run).
    test('a scan started elsewhere: its panel comes in, the tile under the finger stays put', async ({
        page,
        scratch,
    }) => {
        const headers = { 'X-SFE-Request': '1' };
        const panel = page.locator('sfe-scan-panel');
        await page.clock.install();
        await openFolder(page, 'Many photos');
        // Another test's scan may be running or its result shown: over and dismissed first, so ours is the one coming
        // in.
        await expect
            .poll(async () => (await (await page.request.get('api/v1/scan', { headers })).json()).state, {
                timeout: 60_000,
            })
            .not.toBe('running');
        await page.reload();
        await expect(item(page, 'Many photos/Photo 001.jpg')).toBeVisible();
        if (await panel.isVisible()) await panel.getByRole('button', { name: 'Dismiss' }).tap();
        await expect(panel).toBeHidden();

        const tile = item(page, 'Many photos/Photo 006.jpg');
        const before = (await tile.boundingBox())!.y;
        await expect
            .poll(
                async () =>
                    (await (await page.request.post('api/v1/scan', { data: { path: scratch }, headers })).json()).path,
                { timeout: 60_000 },
            )
            .toBe(scratch);
        await page.clock.runFor(31_000);
        await expect(panel).toBeVisible();
        await expect.poll(async () => (await tile.boundingBox())!.y).toBeCloseTo(before, 0);
    });

    // The layouts are in the top bar's View panel: a tap opens it, another chooses the layout, a third closes it.
    test('each layout by a tap: fits, its items open and have their menu', async ({ page }) => {
        await openFolder(page, 'Photos/2025 Mountains');
        const viewButton = page.locator('.view-button');
        for (const view of ['list', 'single', 'timeline', 'grid']) {
            await viewButton.tap();
            await page.locator(`.view-layout[data-view="${view}"]`).tap();
            await expect(page.locator(`.view-layout[data-view="${view}"]`)).toHaveAttribute('aria-pressed', 'true');
            await viewButton.tap();
            await expect(page.locator('#view-panel')).toBeHidden();
            // The timeline lists the pictures (these have no date taken: its last section) in a view of its own.
            const shown = view === 'timeline' ? 'sfe-timeline' : 'sfe-listing';
            await expect(
                page.locator(view === 'timeline' ? '.timeline-cell' : `sfe-listing .files.${view}`).first(),
            ).toBeVisible();
            await expectFitsScreen(page);
            await expectTapTargets(page, shown);
            const photo = page.locator(`${shown} [data-path="Photos/2025 Mountains/Summit.jpg"]`);
            await photo.locator('.item-menu-button').tap();
            await expect(page.locator('.item-menu[role="menu"]')).toBeVisible();
            await closeMenu(page);
            await photo.locator('.item-link').first().tap();
            await expect(page.locator('dialog.viewer[open] .viewer-title strong')).toHaveText('Summit.jpg');
            await page.locator('dialog.viewer[open]').getByRole('button', { name: 'Close' }).tap();
            await expect(page.locator('dialog.viewer[open]')).toHaveCount(0);
        }
    });

    test('the main menu opens from the top bar, fits and closes', async ({ page }) => {
        await openFolder(page, 'Photos');
        await page.getByRole('button', { name: 'More', exact: true }).tap();
        const menu = page.locator('sfe-main-menu [role=menu], sfe-main-menu .popover').first();
        await expect(menu).toBeVisible();
        await expectFitsScreen(page);
        await expectTapTargets(page, 'sfe-main-menu');
        await page.keyboard.press('Escape');
        await expect(menu).toBeHidden();
    });

    test('the main menu closes on a tap outside, and its links work', async ({ page }) => {
        await openFolder(page, 'Photos');
        const more = page.getByRole('button', { name: 'More', exact: true });
        const menu = page.locator('sfe-main-menu #menu');
        await more.tap();
        await expect(menu).toBeVisible();
        // A tap on the folder's summary line ("3 folders · 2 files"), away from the menu: closes it, opens nothing.
        const summary = (await page.locator('.location-bar .summary').boundingBox())!;
        await page.touchscreen.tap(summary.x + 10, summary.y + summary.height / 2);
        await expect(menu).toBeHidden();
        expect(new URL(page.url()).searchParams.get('path')).toBe('Photos');

        await more.tap();
        await menu.getByRole('menuitem', { name: 'Administration' }).tap();
        await expect(page).toHaveURL(/\/admin/);
        await page.goBack();
        await expect(page.locator('sfe-listing [data-path]').first()).toBeVisible();
        expect(new URL(page.url()).searchParams.get('path')).toBe('Photos');
    });
});

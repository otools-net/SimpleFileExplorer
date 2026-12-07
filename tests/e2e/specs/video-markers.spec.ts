// Markers and the A-B loop in the video player (agents/docs/features/video-markers.md), on phones and a computer:
// the Markers button (or its entry in the "⋯" on a narrow phone) opens the panel, a sheet on phones; a marker added
// there shows in its list and as a dot on the seek bar, a tap on it goes there, and its bin removes it.
// The video is a WebM: a browser that can't play it (WebKit on Windows) skips the player's part.
import fs from 'node:fs';
import path from 'node:path';
import type { Page } from '@playwright/test';
import { expect, isSheetWidth, item, openFolder, quietToasts, test } from '../fixtures/test';
import { expectFitsScreen } from '../fixtures/layout';
import { library } from '../paths';
import { press } from '../fixtures/touch';

const player = 'dialog.viewer[open] sfe-video-player';
const panel = `${player} sfe-marker-panel`;

/** A video of this test's own in its scratch folder: no markers yet (the workers share one account). */
function scratchVideo(scratch: string): string {
    fs.copyFileSync(path.join(library, 'Videos/Holidays/Campfire.webm'), path.join(library, scratch, 'Clip.webm'));
    return `${scratch}/Clip.webm`;
}

/** Opens `file`; false when the viewer says this browser can't play it. */
async function openVideo(page: Page, scratch: string, file: string): Promise<boolean> {
    await openFolder(page, scratch);
    await press(page, item(page, file).locator('.item-link').first());
    const message = page.locator('dialog.viewer[open] .viewer-message');
    await expect
        .poll(
            async () =>
                (await message.isVisible()) ||
                (await page.evaluate(
                    (selector) => (document.querySelector(selector) as HTMLVideoElement | null)?.readyState! >= 1,
                    `${player} video`,
                )),
        )
        .toBe(true);
    return !(await message.isVisible());
}

/** The Markers button, or its entry in the "⋯" when the row is too narrow for it. */
async function openPanel(page: Page): Promise<void> {
    const button = page.locator(`${player} .player-markers-button`);
    if (await button.isVisible()) await press(page, button);
    else {
        await press(page, page.locator(`${player} .player-row .overflow-more.shown`));
        await press(page, page.locator('.item-menu[role="menu"] [data-entry="markers"]'));
    }
    await expect(page.locator(panel)).toBeVisible();
}

const position = (page: Page) =>
    page.evaluate((selector) => (document.querySelector(selector) as HTMLVideoElement).currentTime, `${player} video`);

test.describe('@desktop video markers', () => {
    // Other tests' toasts would lie over the taps (quietToasts, fixtures/test.ts).
    test.beforeEach(async ({ page }) => quietToasts(page));
    test('a marker added where the video is shows in the list and on the bar, goes there, and goes', async ({
        page,
        scratch,
    }) => {
        const file = scratchVideo(scratch);
        test.skip(!(await openVideo(page, scratch, file)), 'this browser plays no WebM');
        await page.evaluate((selector) => {
            const video = document.querySelector(selector) as HTMLVideoElement;
            video.pause();
            video.currentTime = 12;
        }, `${player} video`);

        await openPanel(page);
        if (isSheetWidth(page)) {
            const box = (await page.locator(panel).boundingBox())!;
            expect(Math.round(box.width), 'a sheet across the screen').toBe(page.viewportSize()!.width);
        }
        await expectFitsScreen(page);
        await page.locator(`${panel} input`).fill('The fire');
        const added = page.waitForResponse(
            (response) => response.url().includes('videos/markers') && response.request().method() === 'POST',
        );
        await press(page, page.locator(panel).getByRole('button', { name: 'Add for me' }));
        expect((await added).status()).toBe(201);
        await expect(page.locator(`${panel} .marker-go`)).toHaveText(['0:12 · The fire']);
        await expect(page.locator(`${player} .seek-marker`)).toHaveCount(1);

        await page.evaluate((selector) => {
            (document.querySelector(selector) as HTMLVideoElement).currentTime = 30;
        }, `${player} video`);
        await press(page, page.locator(`${panel} .marker-go`));
        await expect.poll(() => position(page)).toBeLessThan(13);

        await press(page, page.locator(panel).getByRole('button', { name: 'Remove' }));
        await expect(page.locator(`${panel} .marker-none`)).toBeVisible();
        await expect(page.locator(`${player} .seek-marker`)).toHaveCount(0);
    });
});

// Resume and watched files (agents/docs/features/watched-and-resume.md), on phones and a computer: a video stopped
// part-way shows a bar on its tile, opens where it stopped with a Start over offer that goes back to the beginning,
// and Mark as watched puts a tick on its tile that the search `watched:yes` finds.
// The video is a WebM: a browser that can't play it (WebKit on Windows) skips the player's part.
import fs from 'node:fs';
import path from 'node:path';
import type { Page } from '@playwright/test';
import { expect, item, openFolder, quietToasts, test } from '../fixtures/test';
import { library } from '../paths';
import { press } from '../fixtures/touch';

const headers = { 'X-SFE-Request': '1' };
const menu = '.item-menu[role="menu"]';
const player = 'dialog.viewer[open] sfe-video-player';

/** A video of this test's own in its scratch folder: a new file, never played (the workers share one account). */
function scratchVideo(scratch: string): string {
    fs.copyFileSync(path.join(library, 'Videos/Holidays/Campfire.webm'), path.join(library, scratch, 'Clip.webm'));
    return `${scratch}/Clip.webm`;
}

/** Where the account stopped in `file`, kept through the API as the player would report it. */
async function stoppedAt(page: Page, file: string, position: number): Promise<void> {
    const saved = await page.request.put('api/v1/me/playback', {
        data: { path: file, position, duration: 40 },
        headers,
    });
    expect(saved.ok(), await saved.text()).toBe(true);
}

/** The video shown plays in this browser; false when the viewer says it can't play it. */
async function playable(page: Page): Promise<boolean> {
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

const position = (page: Page) =>
    page.evaluate((selector) => (document.querySelector(selector) as HTMLVideoElement).currentTime, `${player} video`);

test.describe('@desktop resume and watched files', () => {
    // Other tests' toasts would lie over the taps (quietToasts, fixtures/test.ts).
    test.beforeEach(async ({ page }) => quietToasts(page));
    test('a video stopped part-way shows its bar, goes on from there, and starts over', async ({ page, scratch }) => {
        const file = scratchVideo(scratch);
        await stoppedAt(page, file, 15);
        await openFolder(page, scratch);
        await expect(item(page, file).locator('.playback-bar')).toBeVisible();

        await press(page, item(page, file).locator('.item-link').first());
        test.skip(!(await playable(page)), 'this browser plays no WebM');
        const offer = page.locator(`${player} .resume-offer`);
        await expect(offer).toContainText('Playing from 0:15.');
        await expect.poll(() => position(page)).toBeGreaterThanOrEqual(14);

        await press(page, offer.getByRole('button', { name: 'Start over' }));
        await expect(offer).toBeHidden();
        await expect.poll(() => position(page)).toBeLessThan(5);
    });

    test('Mark as watched puts a tick on the tile, and the search finds it', async ({ page, scratch }) => {
        const file = scratchVideo(scratch);
        await openFolder(page, scratch);
        await expect(item(page, file).locator('.watched-mark')).toBeHidden();

        await press(page, item(page, file).locator('.item-menu-button'));
        const marked = page.waitForResponse((response) => response.url().includes('me/playback/batch'));
        await press(page, page.locator(`${menu} [data-entry="organise"]`));
        await press(page, page.locator(`${menu} [data-entry="watched"]`));
        await marked;
        await expect(item(page, file).locator('.watched-mark')).toBeVisible();

        await page.goto(`./?q=${encodeURIComponent('watched:yes Clip')}&path=${encodeURIComponent(scratch)}`);
        await expect(item(page, file).locator('.watched-mark')).toBeVisible();
    });
});

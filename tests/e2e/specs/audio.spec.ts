// The audio player on a phone (player/audio-player.component.ts): an audio file opened from the listing plays in
// SFE's own player in the viewer, with its controls in reach of a finger and the speed list as a sheet.
// WebKit on Windows plays neither MP3 nor WAV (an iPhone does): the app says it can't play them, and these skip.
import type { Page } from '@playwright/test';
import { expect, isSheetWidth, item, openFolder, test } from '../fixtures/test';
import { expectFitsScreen, expectNothingCut, expectTapTargets } from '../fixtures/layout';
import { tapWhenSettled } from '../fixtures/touch';

const player = (page: Page) => page.locator('dialog.viewer[open] sfe-audio-player');
const menu = '.item-menu[role="menu"]';

/** Opens `Music/<name>` in the viewer, once its details are loaded or the app says it can't play it. */
async function openSong(page: Page, name: string): Promise<void> {
    await openFolder(page, 'Music');
    await tapWhenSettled(page, item(page, `Music/${name}`).locator('.item-link').first());
    const message = page.locator('dialog.viewer[open] .viewer-message');
    await expect
        .poll(
            async () =>
                (await message.isVisible()) ||
                // Not locator.evaluate: it waits for a player the app may have replaced by its message.
                (await page.evaluate(
                    () =>
                        (
                            document.querySelector(
                                'dialog.viewer[open] sfe-audio-player audio',
                            ) as HTMLAudioElement | null
                        )?.readyState! >= 1,
                )),
        )
        .toBe(true);
    test.skip(await message.isVisible(), 'this browser plays no MP3 or WAV');
    await expect(player(page)).toBeVisible();
}

/** Whether the audio element is playing. */
const playing = (page: Page) =>
    player(page)
        .locator('audio')
        .evaluate((audio: HTMLAudioElement) => !audio.paused);

test.describe('audio player', () => {
    test('plays, pauses and jumps forward with its buttons', async ({ page }) => {
        await openSong(page, 'Evening walk.mp3');
        // The title, the artist and the album that the file's tags give (music-tags.md).
        await expect(player(page).locator('.audio-name')).toHaveText('Evening Walk');
        await expect(player(page).locator('.audio-byline')).toHaveText('The Sample Band — Sounds of Home');
        await expect(player(page).locator('.audio-times span').last()).toHaveText('1:35');
        await expectFitsScreen(page);
        await expectNothingCut(page, 'dialog.viewer[open] sfe-audio-player');
        await expectTapTargets(page, 'dialog.viewer[open] .audio-row');

        // The browser may refuse to start it by itself: the play button does.
        if (!(await playing(page))) await player(page).locator('.audio-play').tap();
        await expect.poll(() => playing(page)).toBe(true);
        await player(page).locator('.audio-play').tap();
        await expect.poll(() => playing(page)).toBe(false);

        const before = await player(page)
            .locator('audio')
            .evaluate((audio: HTMLAudioElement) => audio.currentTime);
        await player(page)
            .getByRole('button', { name: /^Forward \d+ seconds?$/ })
            .tap();
        await expect
            .poll(() =>
                player(page)
                    .locator('audio')
                    .evaluate((audio: HTMLAudioElement) => audio.currentTime),
            )
            .toBeGreaterThan(before + 5);
    });

    test('changes the speed from its button, or from the "⋯" when the row is narrow', async ({ page }) => {
        await openSong(page, 'Morning tune.wav');
        const speed = player(page).locator('.player-speed');
        if (await speed.isVisible()) {
            await speed.tap();
        } else {
            await player(page).locator('.overflow-more.shown').tap();
            await page.locator(`${menu} [data-entry="speed"]`).tap();
        }
        await expect(page.locator(menu)).toBeVisible();
        if (isSheetWidth(page)) await expectTapTargets(page, menu);
        await page.locator(`${menu} [data-entry="speed-1.5"]`).tap();

        await expect
            .poll(() =>
                player(page)
                    .locator('audio')
                    .evaluate((audio: HTMLAudioElement) => audio.playbackRate),
            )
            .toBe(1.5);
    });

    test('plays the next audio file of the folder when one ends', async ({ page }) => {
        await openSong(page, 'Lullaby.wav');
        await expect(player(page).locator('.audio-play-next')).toHaveAttribute('aria-pressed', 'true');
        await player(page)
            .locator('audio')
            .evaluate((audio: HTMLAudioElement) => (audio.currentTime = audio.duration - 0.5));
        if (!(await playing(page))) await player(page).locator('.audio-play').tap();

        await expect(page.locator('dialog.viewer[open] .viewer-title strong')).toHaveText('Morning tune.wav');
        await expect(player(page).locator('.audio-name')).toHaveText('Morning tune.wav');
    });
});

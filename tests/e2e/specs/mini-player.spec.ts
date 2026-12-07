// The music player at the bottom of every page (agents/docs/features/mini-player.md) and playlists (playlists.md):
// a folder played from its menu goes on playing while the person browses, its queue edited in the queue sheet; a
// playlist opens as its list of tracks and plays. On phones and a desktop, each test in its scratch folder.
// WebKit on Windows plays neither MP3 nor WAV (an iPhone does): these skip there, as audio.spec.ts does.
import type { Page } from '@playwright/test';
import fs from 'node:fs';
import path from 'node:path';
import { expect, isSheetWidth, item, openFolder, quietScans, quietToasts, test } from '../fixtures/test';
import { expectFitsScreen, expectTapTargets } from '../fixtures/layout';
import { tapWhenSettled } from '../fixtures/touch';
import { library } from '../paths';

const bar = (page: Page) => page.locator('sfe-mini-player');
const audio = (page: Page) => bar(page).locator('audio');
const menu = '.item-menu[role="menu"]';
const songs = ['Lullaby.wav', 'Morning tune.wav'];

/** Copies the short songs of the sample library into the scratch folder. */
function addSongs(scratch: string): void {
    for (const name of songs) fs.copyFileSync(path.join(library, 'Music', name), path.join(library, scratch, name));
}

/** Taps (or clicks) `locator`, as the device does. */
async function press(page: Page, locator: ReturnType<Page['locator']>, touch: boolean): Promise<void> {
    if (touch) await tapWhenSettled(page, locator);
    else await locator.click(); // mouse: the desktop project has no touch screen
}

/** Plays: the browser may refuse to start by itself, the play button does. */
async function expectPlaying(page: Page, touch: boolean): Promise<void> {
    await expect.poll(() => audio(page).evaluate((element: HTMLAudioElement) => element.readyState)).toBeGreaterThan(0);
    if (await audio(page).evaluate((element: HTMLAudioElement) => element.paused))
        await press(page, bar(page).locator('.audio-play'), touch);
    await expect.poll(() => audio(page).evaluate((element: HTMLAudioElement) => !element.paused)).toBe(true);
}

/** Plays the scratch folder from its menu in the folder listing it. */
async function playFolder(page: Page, scratch: string, touch: boolean): Promise<void> {
    await openFolder(page, 'Scratch');
    await press(page, item(page, scratch).locator('.item-menu-button'), touch);
    await press(page, page.locator(`${menu} [data-entry="playFolder"]`), touch);
    await expect(bar(page).locator('.audio-name')).toHaveText('Lullaby.wav');
}

test.describe('@desktop music player', () => {
    test.beforeEach(async ({ page, browserName }) => {
        test.skip(browserName === 'webkit', 'this browser plays no MP3 or WAV on Windows');
        await quietScans(page);
        await quietToasts(page);
    });

    test('plays a folder and goes on while another folder is browsed', async ({ page, scratch, hasTouch }) => {
        addSongs(scratch);
        await playFolder(page, scratch, hasTouch);
        await expectPlaying(page, hasTouch);
        await audio(page).evaluate((element: HTMLAudioElement) => (element.dataset['mark'] = 'same'));

        // Opened by its link: the app changes page, the player stays (a reload would stop it).
        await press(page, item(page, scratch).locator('a.folder'), hasTouch);
        await expect(item(page, `${scratch}/A.jpg`)).toBeVisible();
        await expect(audio(page)).toHaveAttribute('data-mark', 'same');
        expect(await audio(page).evaluate((element: HTMLAudioElement) => !element.paused)).toBe(true);
        await expectFitsScreen(page);
        await expectTapTargets(page, 'sfe-mini-player');

        // The next track, then the queue: two tracks, the second playing.
        await press(page, bar(page).locator('.mini-step').last(), hasTouch);
        await expect(bar(page).locator('.audio-name')).toHaveText('Morning tune.wav');
        await press(page, bar(page).locator('.mini-queue'), hasTouch);
        const tracks = page.locator('.queue-track');
        await expect(tracks).toHaveCount(2);
        await expect(tracks.nth(1)).toHaveClass(/current/);
    });

    test('edits the queue: add, move and remove', async ({ page, scratch, hasTouch }) => {
        addSongs(scratch);
        await playFolder(page, scratch, hasTouch);
        await press(page, item(page, scratch).locator('a.folder'), hasTouch);
        await press(page, item(page, `${scratch}/Lullaby.wav`).locator('.item-menu-button'), hasTouch);
        await press(page, page.locator(`${menu} [data-entry="addToQueue"]`), hasTouch);

        await press(page, bar(page).locator('.mini-queue'), hasTouch);
        const titles = page.locator('.queue-title');
        await expect(titles).toHaveText(['Lullaby.wav', 'Morning tune.wav', 'Lullaby.wav']);
        await press(page, page.locator('.queue-track').nth(1).locator('.queue-down'), hasTouch);
        await expect(titles).toHaveText(['Lullaby.wav', 'Lullaby.wav', 'Morning tune.wav']);
        await press(page, page.locator('.queue-track').nth(2).getByRole('button', { name: 'Remove' }), hasTouch);
        await expect(titles).toHaveText(['Lullaby.wav', 'Lullaby.wav']);
        await expectTapTargets(page, '.queue-sheet');

        // The selection bar shows above the player, not under it.
        // Closed by a tap beside it on a phone (its backdrop), by Esc on a desktop, by its button elsewhere.
        if (isSheetWidth(page))
            await page.locator('sfe-queue-sheet .sheet-backdrop').tap({ position: { x: 20, y: 20 } });
        else if (!hasTouch) await page.keyboard.press('Escape');
        else await press(page, bar(page).locator('.mini-queue'), hasTouch);
        await expect(page.locator('.queue-sheet')).toBeHidden();
        await press(page, item(page, `${scratch}/A.jpg`).locator('.select-box'), hasTouch);
        await expect(page.locator('.selection-bar')).toBeVisible();
        const dock = await page.locator('.selection-bar').boundingBox();
        const player = await bar(page).boundingBox();
        expect(dock!.y + dock!.height).toBeLessThanOrEqual(player!.y + 1);
    });

    test('opens a playlist, shows what it misses and plays it', async ({ page, scratch, hasTouch }) => {
        addSongs(scratch);
        const playlist = ['#EXTM3U', '#EXTINF:12,Sample - Lullaby', 'Lullaby.wav', 'Gone.mp3', 'http://radio/live'];
        fs.writeFileSync(path.join(library, scratch, 'Evening.m3u8'), playlist.join('\n'));
        await openFolder(page, scratch);
        await expect(page.locator('dialog.viewer')).toBeAttached();
        await press(page, item(page, `${scratch}/Evening.m3u8`).locator('.item-link').first(), hasTouch);

        const view = page.locator('dialog.viewer[open] sfe-playlist-view');
        await expect(view.locator('.playlist-entry')).toHaveCount(3);
        await expect(view.locator('.playlist-entry.unplayable')).toHaveCount(2);
        await expect(view.locator('.playlist-entry').nth(1).locator('.playlist-byline')).toHaveText(
            'Not found: Gone.mp3',
        );
        await press(page, view.locator('[data-playlist-play]'), hasTouch);
        await expect(page.locator('dialog.viewer[open]')).toHaveCount(0);
        await expect(bar(page).locator('.audio-name')).toHaveText('Lullaby.wav');
        await expectPlaying(page, hasTouch);
    });

    test('keeps the queue, paused, after a reload', async ({ page, scratch, hasTouch }) => {
        addSongs(scratch);
        await playFolder(page, scratch, hasTouch);
        await expectPlaying(page, hasTouch);
        await page.reload();
        await expect(bar(page).locator('.audio-name')).toHaveText('Lullaby.wav');
        expect(await audio(page).evaluate((element: HTMLAudioElement) => element.paused)).toBe(true);
        await press(page, bar(page).locator('.mini-queue'), hasTouch);
        await expect(page.locator('.queue-track')).toHaveCount(2);
    });
});

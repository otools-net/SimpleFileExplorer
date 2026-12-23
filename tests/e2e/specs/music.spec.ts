// Music tags (agents/docs/features/music-tags.md): the tags that scans read from audio files are searched with
// `artist:` and the other music terms, put into words by the search explanation, and shown in the details panel.
import type { Page } from '@playwright/test';
import { expect, item, openFolder, quietToasts, test } from '../fixtures/test';
import { expectFitsScreen } from '../fixtures/layout';
import { press } from '../fixtures/touch';

const song = 'Music/Evening walk.mp3';

/** Runs `query` from the search box of the Music folder. */
async function search(page: Page, query: string): Promise<void> {
    await openFolder(page, 'Music');
    const box = page.getByRole('combobox', { name: 'Search', exact: true });
    await press(page, box);
    await box.fill(query);
    await box.press('Enter');
}

test.describe('@desktop music tags', () => {
    // Other tests' toasts would lie over the taps (quietToasts, fixtures/test.ts).
    test.beforeEach(async ({ page }) => quietToasts(page));
    test('artist: finds the songs of an artist, and the explanation says so', async ({ page }) => {
        await search(page, 'artist:"sample band"');

        await expect(item(page, song)).toBeVisible();
        await expect(item(page, 'Music/Lullaby.wav')).toHaveCount(0);
        await expectFitsScreen(page);
        await press(page, page.locator('.search-options-button'));
        await press(page, page.locator('[role="menu"] [data-entry="explainSearch"]'));
        await expect(page.getByText('by an artist whose name contains', { exact: false }).first()).toBeVisible();
    });

    test('the other music terms find it too, and an excluded one leaves it out', async ({ page }) => {
        await search(page, 'album:home genre:ambient year:2020..2029');
        await expect(item(page, song)).toBeVisible();

        await search(page, '-artist:"sample band" e:mp3,e:wav');
        await expect(item(page, 'Music/Lullaby.wav')).toBeVisible();
        await expect(item(page, song)).toHaveCount(0);
    });
});

test.describe('@desktop audio thumbnails', () => {
    // Other tests' toasts would lie over the taps (quietToasts, fixtures/test.ts).
    test.beforeEach(async ({ page }) => quietToasts(page));
    test('@ffmpeg an audio file without a cover shows its waveform on its tile', async ({ page }) => {
        test.skip(
            !process.env.SFE_E2E_FFMPEG,
            'no ffmpeg: set SFE_E2E_FFMPEG (or SFE_TEST_FFMPEG), or put it on the PATH',
        );
        await openFolder(page, 'Music');
        const preview = item(page, 'Music/Lullaby.wav').locator('img').first();

        await expect
            .poll(() => preview.evaluate((img: HTMLImageElement) => img.complete && img.naturalWidth), {
                timeout: 30_000,
            })
            .toBe(480);
        // Square, as the tile was before it arrived: the listing doesn't move.
        expect(await preview.evaluate((img: HTMLImageElement) => img.naturalHeight)).toBe(480);
        await expect(preview).toHaveAttribute('src', /api\/v1\/thumbnails\/Music\/Lullaby\.wav/);
    });
});

test.describe('@desktop-only music tags in the details panel', () => {
    // Other tests' toasts would lie over the taps (quietToasts, fixtures/test.ts).
    test.beforeEach(async ({ page }) => quietToasts(page));
    test('the panel shows the tags of the selected audio file', async ({ page }) => {
        await openFolder(page, 'Music');
        await page.keyboard.press('i');
        await item(page, song).hover(); // mouse: the panel is the desktop's
        await item(page, song).locator('.select-box').click(); // mouse: the panel is the desktop's

        const music = page.locator('aside.details-panel sfe-music-details');
        await expect(music.locator('.music-title')).toHaveText('Evening Walk');
        await expect(music.locator('.music-artist')).toHaveText('The Sample Band');
        await expect(music.locator('.music-album')).toHaveText('Sounds of Home');
    });
});

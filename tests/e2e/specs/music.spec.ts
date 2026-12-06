// Music tags (agents/docs/features/music-tags.md): the tags that scans read from audio files are searched with
// `artist:` and the other music terms, put into words by the search explanation, and shown in the details panel.
import type { Page } from '@playwright/test';
import { expect, item, openFolder, test } from '../fixtures/test';
import { expectFitsScreen } from '../fixtures/layout';

const song = 'Music/Evening walk.mp3';

/** Runs `query` from the search box of the Music folder. */
async function search(page: Page, query: string): Promise<void> {
    await openFolder(page, 'Music');
    const box = page.getByRole('combobox', { name: 'Search', exact: true });
    await box.click();
    await box.fill(query);
    await box.press('Enter');
}

test.describe('@desktop music tags', () => {
    test('artist: finds the songs of an artist, and the explanation says so', async ({ page }) => {
        await search(page, 'artist:"sample band"');

        await expect(item(page, song)).toBeVisible();
        await expect(item(page, 'Music/Lullaby.wav')).toHaveCount(0);
        await expectFitsScreen(page);
        await page.getByRole('button', { name: 'Explain this search' }).click();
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

test.describe('@desktop-only music tags in the details panel', () => {
    test('the panel shows the tags of the selected audio file', async ({ page }) => {
        await openFolder(page, 'Music');
        await page.keyboard.press('i');
        await item(page, song).hover();
        await item(page, song).locator('.select-box').click();

        const music = page.locator('aside.details-panel sfe-music-details');
        await expect(music.locator('.music-title')).toHaveText('Evening Walk');
        await expect(music.locator('.music-artist')).toHaveText('The Sample Band');
        await expect(music.locator('.music-album')).toHaveText('Sounds of Home');
    });
});

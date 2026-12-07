// The folder filter on phones and computers (agents/docs/features/folder-filter.md): the folder narrowed to the names
// that contain a text, "N of M items", Select all on the matches only, Esc and another folder ending it.
import type { Page } from '@playwright/test';
import { expect, openFolder, test } from '../fixtures/test';
import { expectFitsScreen, expectTapTargets } from '../fixtures/layout';

const folder = 'Photos/2025 Mountains';
const button = (page: Page) => page.locator('section.location .filter-button');
const box = (page: Page) => page.locator('sfe-folder-filter input');
const listed = (page: Page) => page.locator('sfe-listing [data-path]');

test.describe('folder filter', () => {
    test('typing narrows the folder, Select all takes the matches, Esc shows it whole again @desktop', async ({
        page,
    }) => {
        await openFolder(page, folder);
        await expect(listed(page)).toHaveCount(6);
        await expectTapTargets(page, 'section.location .sort');
        await button(page).click();
        await expect(box(page)).toBeFocused();
        // Autumn lake, Blue hour, Summit.
        await box(page).fill('U');

        await expect(listed(page)).toHaveCount(3);
        await expect(listed(page).first()).toHaveAttribute('data-path', `${folder}/Autumn lake.jpg`);
        await expect(page.locator('.folder-filter-count')).toHaveText('3 of 6 items');
        await expectFitsScreen(page);
        expect(new URL(page.url()).searchParams.has('nameFilter')).toBe(false);

        await listed(page).first().locator('.select-box').click();
        await page.locator('.selection-dock').getByRole('button', { name: 'Select all' }).click();
        await expect(page.locator('sfe-listing .selected')).toHaveCount(3);

        await box(page).press('Escape');
        await expect(box(page)).toHaveCount(0);
        await expect(listed(page)).toHaveCount(6);
    });

    test('no name matching says so; opening another folder ends the filter @desktop', async ({ page }) => {
        await openFolder(page, folder);
        await button(page).click();
        await box(page).fill('nothing like it');
        await expect(page.locator('sfe-listing .empty h2')).toHaveText('No name matches');

        await page.locator('section.location .crumbs a', { hasText: 'Photos' }).click();
        await expect(page).toHaveURL(/path=Photos(&|$)/);
        await expect(box(page)).toHaveCount(0);
        await expect(listed(page).first()).toBeVisible();
        await expect(button(page)).toHaveAttribute('aria-pressed', 'false');
    });

    test('F opens the filter and the box takes the focus @desktop-only', async ({ page }) => {
        await openFolder(page, folder);
        await listed(page).first().focus();
        await page.keyboard.press('f');
        await expect(box(page)).toBeFocused();
        await page.keyboard.type('lake');
        await expect(listed(page)).toHaveCount(1);
        await page.keyboard.press('Escape');
        await expect(listed(page)).toHaveCount(6);
    });
});

// Favourites and ratings on a phone (agents/docs/features/favourites-and-ratings.md): the item menu adds a file to the
// favourites and its heart then shows, a tap on that heart takes it out, a long press still selects (no heart
// toggled), the selection bar adds several, the viewer's menu rates (one rating per file, for the space), and the
// search finds and sorts them.
import type { Page } from '@playwright/test';
import { expect, item, openFolder, test } from '../fixtures/test';
import { longPress, needsTouchGestures, tapWhenSettled } from '../fixtures/touch';

const menu = '.item-menu[role="menu"]';
const heart = (page: Page, path: string) => item(page, path).locator('.favourite-button');
const viewer = (page: Page) => page.locator('dialog.viewer[open]');
/** The server's answer to a change of favourites or ratings: it shows at once, and a page left before it is lost. */
const saved = (page: Page) =>
    page.waitForResponse((response) => /\/(me\/favourites|file-ratings)/.test(response.url()));

/** Opens the menu of `path` and taps `entry`, in the submenus `within` first ("Organise ▸", "Rating ▸"). */
async function fromItemMenu(page: Page, path: string, entry: string, ...within: string[]): Promise<void> {
    await tapWhenSettled(page, item(page, path).locator('.item-menu-button'));
    for (const submenu of within) await page.locator(`${menu} [data-entry="${submenu}"]`).tap();
    await page.locator(`${menu} [data-entry="${entry}"]`).tap();
    await expect(page.locator(menu)).toBeHidden();
}

test.describe('favourites and ratings', () => {
    test('the menu adds a favourite, its heart shows, and a tap on the heart takes it out', async ({
        page,
        scratch,
    }) => {
        await openFolder(page, scratch);
        const path = `${scratch}/A.jpg`;
        await expect(heart(page, path)).toBeHidden();

        const added = saved(page);
        await fromItemMenu(page, path, 'favourite', 'organise');
        await added;
        await expect(heart(page, path)).toBeVisible();
        await expect(heart(page, path)).toHaveAttribute('aria-pressed', 'true');

        // Still there after a reload: the server keeps it.
        await openFolder(page, scratch);
        await expect(heart(page, path)).toHaveAttribute('aria-pressed', 'true');
        await tapWhenSettled(page, heart(page, path));
        await expect(heart(page, path)).toBeHidden();
    });

    test('a long press selects and toggles no heart; the selection bar adds the files', async ({
        page,
        browserName,
        scratch,
    }) => {
        needsTouchGestures(browserName);
        await openFolder(page, scratch);
        const [a, b] = [`${scratch}/A.jpg`, `${scratch}/B.jpg`];

        await longPress(page, item(page, a));
        await expect(item(page, a)).toHaveClass(/selected/);
        await expect(heart(page, a)).toBeHidden();
        await item(page, b).locator('.select-box').tap();
        // In the bar, or in its "⋯" on a narrow phone.
        const button = page.locator('.selection-bar .selection-favourite');
        if (await button.isVisible()) await button.tap();
        else {
            await page.locator('.selection-bar .selection-more').tap();
            await page.locator(`${menu} [data-entry="favourite"]`).tap();
        }

        await expect(heart(page, a)).toHaveAttribute('aria-pressed', 'true');
        await expect(heart(page, b)).toHaveAttribute('aria-pressed', 'true');
    });

    test('the viewer rates the file shown, and the search finds it', async ({ page, scratch }) => {
        await openFolder(page, scratch);
        const path = `${scratch}/C.jpg`;
        await tapWhenSettled(page, item(page, path).locator('.item-link').first());
        await expect(viewer(page).locator('.viewer-title strong')).toHaveText('C.jpg');
        await viewer(page).locator('.viewer-menu-button').tap();
        // Rating is under Organise (the item menu's groups: context-menu.md).
        await page.locator(`${menu} [data-entry="organise"]`).tap();
        await page.locator(`${menu} [data-entry="rating"]`).tap();
        const rated = saved(page);
        await page.locator(`${menu} [data-entry="rating4"]`).tap();
        await rated;
        await expect(page.locator(menu)).toBeHidden();
        await page.keyboard.press('Escape');
        await expect(viewer(page)).toHaveCount(0);

        await page.goto(`./?path=${encodeURIComponent(scratch)}&q=${encodeURIComponent('rating:>=4')}`);
        await expect(item(page, path)).toBeVisible();
        await expect(page.locator('sfe-listing [data-path]')).toHaveCount(1);

        // Sorted by rating, the rated file comes first, before the others.
        await page.goto(`./?path=${encodeURIComponent(scratch)}&q=${encodeURIComponent('e:jpg')}&sort=rating&desc=1`);
        await expect(page.locator('sfe-listing [data-path]').first()).toHaveAttribute('data-path', path);
        const cleared = saved(page);
        await fromItemMenu(page, path, 'rating0', 'organise', 'rating');
        await cleared;
    });
});

// An order per folder on a phone (agents/docs/features/folder-order.md): a folder keeps its own order, by size, while
// the folder above it is listed by name; the sort button, whose menu keeps it, is in reach of a finger.
import type { Page } from '@playwright/test';
import { expect, openFolder, test } from '../fixtures/test';
import { expectTapTargets } from '../fixtures/layout';

const sortButton = (page: Page) => page.locator('section.location .sort-button');
const KEPT = /This folder keeps this order\./;

/** Chooses an entry of the sort button's menu: a field (`sort-size`), a direction or `keepOrder`. */
async function choose(page: Page, entry: string): Promise<void> {
    await sortButton(page).tap();
    await page.locator(`.item-menu[role="menu"] [data-entry="${entry}"]`).tap();
    await expect(page.locator('.item-menu[role="menu"]')).toHaveCount(0);
}

test.describe('folder order', () => {
    test('a folder keeps its own order while the folder above is listed by name', async ({ page, scratch }) => {
        await openFolder(page, scratch);
        await expect(sortButton(page)).toBeVisible();
        await expectTapTargets(page, 'section.location .sort');
        // The scratch folder kept by size.
        await choose(page, 'sort-size');
        await expect(sortButton(page)).toHaveAttribute('title', /^Sorted by Size/);
        await choose(page, 'keepOrder');
        await expect(sortButton(page)).toHaveAttribute('title', KEPT);
        await expect(sortButton(page).locator('.sort-kept')).toBeVisible();

        // Its parent, by name: the address doesn't carry the folder's own order.
        await page.locator('section.location a.icon-button[aria-label="Parent folder"]').tap();
        await choose(page, 'sort-name');
        await expect(sortButton(page)).not.toHaveAttribute('title', KEPT);

        // Back in it, from an address that says "by name": it is listed by size again.
        await page.goto(`./?path=${encodeURIComponent(scratch)}&sort=name`);
        await expect(page.locator('sfe-listing [data-path]').first()).toBeVisible();
        await expect(sortButton(page)).toHaveAttribute('title', /^Sorted by Size.*This folder keeps this order\./);

        // The viewer steps through the files in the folder's own order, as the listing shows them.
        const files = page.locator('sfe-listing [data-path$=".jpg"]');
        const listed = (await files.evaluateAll((items) => items.map((item) => item.getAttribute('data-path')))).map(
            (path) => path!.split('/').pop(),
        );
        expect(listed).toHaveLength(3);
        await files.first().tap();
        const viewer = page.locator('dialog.viewer[open]');
        const shown = viewer.locator('.viewer-title strong');
        await expect(shown).toHaveText(listed[0]!);
        for (const name of listed.slice(1)) {
            await viewer.locator('.viewer-nav.next').tap();
            await expect(shown).toHaveText(name!);
        }
        await page.keyboard.press('Escape');
        await expect(viewer).toBeHidden();

        // Forgotten: the order of the others.
        await choose(page, 'keepOrder');
        await expect(sortButton(page)).not.toHaveAttribute('title', KEPT);
        await expect(sortButton(page)).toHaveAttribute('title', /^Sorted by Name/);
    });
});

// An order per folder on a phone (agents/docs/features/folder-order.md): a folder keeps its own order, by size, while
// the folder above it is listed by name; the button that keeps it is in reach of a finger.
import type { Page } from '@playwright/test';
import { expect, openFolder, test } from '../fixtures/test';
import { expectTapTargets } from '../fixtures/layout';

const sort = (page: Page) => page.locator('section.location #sort-select');
const keep = (page: Page) => page.locator('section.location .sort-keep');

test.describe('folder order', () => {
    test('a folder keeps its own order while the folder above is listed by name', async ({ page, scratch }) => {
        await openFolder(page, scratch);
        await expect(keep(page)).toBeVisible();
        await expectTapTargets(page, 'section.location .sort');
        // The scratch folder kept by size, largest first.
        await sort(page).selectOption('size');
        await expect(sort(page)).toHaveValue('size');
        await keep(page).tap();
        await expect(keep(page)).toHaveAttribute('aria-pressed', 'true');

        // Its parent, by name: the address doesn't carry the folder's own order.
        await page.locator('section.location a.icon-button[aria-label="Parent folder"]').tap();
        await sort(page).selectOption('name');
        await expect(keep(page)).toHaveAttribute('aria-pressed', 'false');

        // Back in it, from an address that says "by name": it is listed by size again.
        await page.goto(`./?path=${encodeURIComponent(scratch)}&sort=name`);
        await expect(page.locator('sfe-listing [data-path]').first()).toBeVisible();
        await expect(sort(page)).toHaveValue('size');
        await expect(keep(page)).toHaveAttribute('aria-pressed', 'true');

        // Forgotten: the order of the others.
        await keep(page).tap();
        await expect(keep(page)).toHaveAttribute('aria-pressed', 'false');
        await expect(sort(page)).toHaveValue('name');
    });
});

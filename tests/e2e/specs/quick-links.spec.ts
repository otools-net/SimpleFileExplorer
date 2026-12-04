// Quick links on a phone: added from an item's menu, opened from the sidebar (an overlay on
// phones, closed by opening a link), removed by a tap. Each test its own folder: the links are the account's, shared
// by the projects running at once.
import { expect, item, openFolder, test } from '../fixtures/test';
import { expectFitsScreen, expectNothingCut, expectTapTargets } from '../fixtures/layout';

test('add a folder to the quick links, open it from the sidebar, remove it', async ({ page, scratch }) => {
    const folder = `${scratch}/Inside`;
    await openFolder(page, scratch);
    await item(page, folder).locator('.item-menu-button').tap();
    await page.locator('.item-menu[role="menu"] [data-entry="quickLink"]').tap();

    const toggle = page.locator('.sidebar-toggle');
    const link = page.locator(`.quick-link[data-quick-link="${folder}"]`);
    if ((await toggle.getAttribute('aria-expanded')) !== 'true') await toggle.tap();
    await expect(link).toBeVisible();
    await expectFitsScreen(page);
    await expectNothingCut(page, '#sidebar');
    await expectTapTargets(page, '.quick-link-list');

    await link.locator('.quick-link-target').tap();
    await expect.poll(() => new URL(page.url()).searchParams.get('path')).toBe(folder);
    // A phone's sidebar covers the page: opening a link closes it.
    if (page.viewportSize()!.width <= 640) await expect(toggle).toHaveAttribute('aria-expanded', 'false');

    if ((await toggle.getAttribute('aria-expanded')) !== 'true') await toggle.tap();
    await link.locator('.quick-link-remove').tap();
    await expect(link).toHaveCount(0);
});

// A saved search: from the search's menu (the ⋯ beside the path on phones), named, run again from the sidebar.
// Each project its own name: the links are the account's, shared by the projects running at once.
test('save a search, run it from the sidebar, remove it', async ({ page }, testInfo) => {
    // Not a prefix of another project's name (android, android-small).
    const name = `Lakes for ${testInfo.project.name} only`;
    await openFolder(page, 'Photos');
    const box = page.getByRole('combobox', { name: 'Search', exact: true });
    await box.tap();
    await box.fill('lake');
    await box.press('Enter');
    await expect(page.locator('sfe-listing [data-path="Photos/2025 Mountains/Autumn lake.jpg"]')).toBeVisible();

    const more = page.locator('button.location-more');
    if (await more.isVisible()) {
        await more.tap();
        await page.locator('[role="menu"] [data-entry="saveSearch"]').tap();
    } else {
        await page.locator('.search-save-button').tap();
    }
    const field = page.locator('sfe-search-link-dialog input[name="name"]');
    await expect(field).toHaveValue('Files with “lake” in their name');
    await expectFitsScreen(page);
    await field.fill(name);
    await page.locator('button[type="submit"][form="search-link-form"]').tap();
    await expect(field).toBeHidden();

    await openFolder(page, 'Music');
    const toggle = page.locator('.sidebar-toggle');
    const link = page.locator('.quick-link[data-kind="search"]', { hasText: name });
    if ((await toggle.getAttribute('aria-expanded')) !== 'true') await toggle.tap();
    await expect(link).toBeVisible();
    await expectTapTargets(page, '.quick-link-list');
    await link.locator('.quick-link-target').tap();
    await expect.poll(() => new URL(page.url()).searchParams.get('q')).toBe('lake');
    expect(new URL(page.url()).searchParams.get('path')).toBe('Photos');

    if ((await toggle.getAttribute('aria-expanded')) !== 'true') await toggle.tap();
    await link.locator('.quick-link-remove').tap();
    await expect(link).toHaveCount(0);
});

// The search box's suggestions and its filter panel (agents/docs/features/search-filters.md): a tag completed by a
// tap, a folder opened from its suggestion, a filter built in the panel (a sheet on phones), the counts.
import type { Page } from '@playwright/test';
import { expect, isSheetWidth, item, openFolder, quietToasts, test } from '../fixtures/test';
import { expectFitsScreen, expectTapTargets } from '../fixtures/layout';

const headers = { 'X-SFE-Request': '1' };

/** A tag of this test's own, its name one word (a word typed in the box), on the scratch folder's A.jpg. */
async function tagA(page: Page, scratch: string): Promise<string> {
    const info = test.info();
    const name = `Suggested${info.project.name.replace(/\W/g, '')}${info.repeatEachIndex}${info.retry}`;
    const created = await page.request.post('api/v1/tags', { data: { name }, headers });
    expect(created.ok(), await created.text()).toBe(true);
    const tagged = await page.request.post('api/v1/file-tags', {
        data: { paths: [`${scratch}/A.jpg`], add: [(await created.json()).id] },
        headers,
    });
    expect(tagged.ok(), await tagged.text()).toBe(true);
    return name;
}

/**
 * The filter panel while a search shows: its button, or on narrow phones (where the explain button takes its place)
 * the folder's ⋯ menu.
 */
async function openFiltersOfTheSearch(page: Page): Promise<void> {
    if (page.viewportSize()!.width > 400) {
        await page.getByRole('button', { name: 'Filters', exact: true }).tap();
        return;
    }
    await page.locator('.location-more').first().tap();
    await page.getByRole('menuitem', { name: /^Filters/ }).tap();
}

const box = (page: Page) => page.getByRole('combobox', { name: 'Search', exact: true });

test.describe('search suggestions', () => {
    // Other tests' toasts would lie over the taps (quietToasts, fixtures/test.ts).
    test.beforeEach(async ({ page }) => quietToasts(page));
    test('a tag is completed by a tap on its suggestion, and searched', async ({ page, scratch }) => {
        const name = await tagA(page, scratch);
        await openFolder(page, scratch);
        await box(page).tap();
        await box(page).pressSequentially(name.slice(0, -1).toLowerCase());
        const option = page.locator('li.search-suggestion[data-kind=tag]', { hasText: name });
        await expect(option).toBeVisible();
        await expectFitsScreen(page);
        await expectTapTargets(page, '.search-tag-options');
        await option.tap();
        await expect(box(page)).toHaveValue(`t:${name} `);
        await expect(page).toHaveURL(new RegExp(`[?&]q=t(:|%3A)${name}(&|$)`));
        await expect(item(page, `${scratch}/A.jpg`)).toBeVisible();
    });

    test('a folder suggested is opened', async ({ page }) => {
        await openFolder(page, 'Photos');
        await box(page).tap();
        await box(page).pressSequentially('2025 m'.slice(0, 3));
        const option = page.locator('li.search-suggestion[data-kind=folder]', { hasText: '2025 Mountains' });
        await expect(option).toBeVisible();
        await option.tap();
        await expect(page.locator('sfe-listing [data-path="Photos/2025 Mountains/Summit.jpg"]')).toBeVisible();
        await expect(box(page)).toHaveValue('');
    });
});

test.describe('@desktop-only search suggestion keys', () => {
    // Other tests' toasts would lie over the taps (quietToasts, fixtures/test.ts).
    test.beforeEach(async ({ page }) => quietToasts(page));
    test('Tab completes a term name, the arrows and Enter take its value', async ({ page }) => {
        await openFolder(page, 'Photos');
        await box(page).click(); // mouse: desktop only (keys)
        await box(page).pressSequentially('typ');
        await expect(page.locator('li.search-suggestion', { hasText: 'type:' })).toBeVisible();
        await page.keyboard.press('Tab');
        await expect(box(page)).toHaveValue('type:');
        await expect(page.locator('li.search-suggestion', { hasText: 'image' })).toBeVisible();
        await page.keyboard.press('ArrowDown');
        await page.keyboard.press('Enter');
        await expect(box(page)).toHaveValue('type:image ');
        await expect(page).toHaveURL(/[?&]q=type(:|%3A)image(&|$)/);
    });
});

test.describe('filter panel', () => {
    // Other tests' toasts would lie over the taps (quietToasts, fixtures/test.ts).
    test.beforeEach(async ({ page }) => quietToasts(page));
    test('a filter built in the panel is written into the search; the counts narrow it', async ({ page }) => {
        await openFolder(page, 'Photos');
        await page.getByRole('button', { name: 'Filters', exact: true }).tap();
        const panel = page.locator('dialog.search-filters[open]');
        await expect(panel).toBeVisible();
        await expectFitsScreen(page);
        if (isSheetWidth(page)) {
            const sheet = (await panel.boundingBox())!;
            expect(sheet.width).toBeGreaterThanOrEqual(page.viewportSize()!.width - 1);
        }

        await panel.getByText('Photos', { exact: true }).tap();
        await panel.getByRole('button', { name: 'Search', exact: true }).tap();
        await expect(panel).toHaveCount(0);
        await expect(page).toHaveURL(/[?&]q=type(:|%3A)image(&|$)/);
        await expect(page.locator('sfe-listing [data-path="Photos/Sunrise.jpg"]')).toBeVisible();

        await openFiltersOfTheSearch(page);
        await expect(panel.locator('input[name=type-image]')).toBeChecked();
        await panel.getByRole('button', { name: 'Show counts' }).tap();
        await expect(panel.locator('.search-filters-count-summary')).toContainText('The search finds');
        const png = panel.locator('.search-filters-count', { hasText: 'png' });
        await png.scrollIntoViewIfNeeded();
        await png.tap();
        // A term that the panel has no field for (e:) stays before the panel's own.
        await expect(page).toHaveURL(/[?&]q=e(:|%3A)png(\+|%20)type(:|%3A)image(&|$)/);
        await expect(page.locator('sfe-listing [data-path="Photos/Desert road.png"]')).toBeVisible();
    });
});

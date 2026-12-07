// Descriptions of files (agents/docs/features/descriptions.md): written in place in the details panel (computers) or
// in the properties sheet opened from the viewer (phones too); shown in a folding strip under the viewer that leaves
// the picture its room; found by the search with desc:.
import type { Locator, Page } from '@playwright/test';
import { expect, item, openFolder, quietToasts, test } from '../fixtures/test';
import { press, tapWhenSettled } from '../fixtures/touch';

const viewer = (page: Page) => page.locator('dialog.viewer[open]');
const menu = '.item-menu[role="menu"]';
const saved = (page: Page) =>
    page.waitForResponse((response) => response.url().includes('file-notes') && response.request().method() === 'PUT');

/** Writes `text` in the description editor inside `within`, and saves it. */
async function write(page: Page, within: Locator, text: string): Promise<void> {
    await press(page, within.getByRole('button', { name: 'Add a description' }));
    await within.getByRole('textbox', { name: 'Description of the file' }).fill(text);
    const done = saved(page);
    await press(page, within.getByRole('button', { name: 'Save' }));
    expect((await done).ok()).toBe(true);
}

/** The files of `folder` that `query` finds. */
async function search(page: Page, folder: string, query: string): Promise<void> {
    await page.goto(`./?path=${encodeURIComponent(folder)}&q=${encodeURIComponent(query)}`);
}

test.describe('@desktop-only descriptions in the details panel', () => {
    // Other tests' toasts would lie over the taps (quietToasts, fixtures/test.ts).
    test.beforeEach(async ({ page }) => quietToasts(page));
    test('a description written in the panel shows under the viewer and is found', async ({ page, scratch }) => {
        await openFolder(page, scratch);
        await page.keyboard.press('i');
        const panel = page.locator('aside.details-panel');
        const photo = `${scratch}/A.jpg`;
        await item(page, photo).hover(); // mouse: the panel is the desktop's
        await item(page, photo).locator('.select-box').click(); // mouse: the panel is the desktop's
        await expect(panel.locator('.details-title')).toHaveText('A.jpg');

        await write(page, panel, 'A day at the **beach**, by the sea.');
        await expect(panel.locator('sfe-file-note .note-body strong')).toHaveText('beach');
        await expect(panel.locator('.note-byline')).toContainText('Written by');

        // The viewer shows it folded to its first line, then whole; the picture keeps its own room above it. (A click
        // while something is selected selects: Escape first.)
        await page.locator('main.page').click({ position: { x: 5, y: 5 } }); // mouse: desktop only
        await page.keyboard.press('Escape');
        await expect(item(page, photo)).not.toHaveClass(/selected/);
        await item(page, photo).locator('.item-link').first().click(); // mouse: desktop only
        const strip = viewer(page).locator('.viewer-note');
        await expect(strip.locator('.note-preview')).toHaveText('A day at the beach, by the sea.');
        await strip.locator('.note-toggle').click(); // mouse: desktop only
        await expect(strip.locator('.note-body strong')).toHaveText('beach');
        const stage = (await viewer(page).locator('.viewer-stage').boundingBox())!;
        expect(stage.y + stage.height).toBeLessThanOrEqual((await strip.boundingBox())!.y + 1);
        await page.keyboard.press('Escape');
        await expect(viewer(page)).toHaveCount(0);

        await search(page, scratch, 'desc:"by the sea"');
        await expect(item(page, photo)).toBeVisible();
        await expect(page.locator('sfe-listing [data-path]')).toHaveCount(1);
    });
});

test.describe('descriptions from the viewer', () => {
    // Other tests' toasts would lie over the taps (quietToasts, fixtures/test.ts).
    test.beforeEach(async ({ page }) => quietToasts(page));
    test('the properties sheet of the file shown writes its description, and the search finds it', async ({
        page,
        scratch,
    }) => {
        await openFolder(page, scratch);
        const path = `${scratch}/C.jpg`;
        await tapWhenSettled(page, item(page, path).locator('.item-link').first());
        await expect(viewer(page).locator('.viewer-title strong')).toHaveText('C.jpg');
        await expect(viewer(page).locator('.viewer-note')).toHaveCount(0);
        await tapWhenSettled(page, viewer(page).locator('.viewer-menu-button'));
        await tapWhenSettled(page, page.locator(`${menu} [data-entry="properties"]`));
        const sheet = page.locator('.properties-dialog');
        await write(page, sheet, 'Grandma in the garden');
        await expect(sheet.locator('.note-body')).toHaveText('Grandma in the garden');
        await page.keyboard.press('Escape');
        await expect(sheet).toBeHidden();

        // The viewer, still open, now has the strip.
        await expect(viewer(page).locator('.viewer-note .note-preview')).toHaveText('Grandma in the garden');
        await page.keyboard.press('Escape');
        await expect(viewer(page)).toHaveCount(0);

        await search(page, scratch, 'desc:grandma');
        await expect(item(page, path)).toBeVisible();
        await expect(page.locator('sfe-listing [data-path]')).toHaveCount(1);
    });
});

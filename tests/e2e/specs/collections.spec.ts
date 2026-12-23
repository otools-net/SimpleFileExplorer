// Collections (agents/docs/features/collections.md): Add to collection… makes one from a file's menu, the selection
// bar adds more, its page lists them in its order and opens them in the viewer, Move up / Move down (phones) and a drag
// (desktop) change the order, Use as cover changes its picture.
import type { Page, TestInfo } from '@playwright/test';
import { expect, item, openFolder, quietToasts, test } from '../fixtures/test';
import { press } from '../fixtures/touch';

const menu = '.item-menu[role="menu"]';
const dialog = (page: Page) => page.locator('dialog.collection-dialog[open]');
const tiles = (page: Page) => page.locator('sfe-listing [data-path]');

/** A name of this test's own: the devices run at once, as the same account. */
function nameOf(testInfo: TestInfo): string {
    return `Album ${testInfo.project.name} ${testInfo.testId} ${testInfo.retry}`;
}

/** Opens the menu of `path` and picks `entry`, in the submenu `within` first ("Organise ▸"). */
async function fromItemMenu(page: Page, path: string, entry: string, within?: string): Promise<void> {
    await press(page, item(page, path).locator('.item-menu-button'));
    if (within) await press(page, page.locator(`${menu} [data-entry="${within}"]`));
    await press(page, page.locator(`${menu} [data-entry="${entry}"]`));
    await expect(page.locator(menu)).toBeHidden();
}

/** A new collection holding the scratch folder's A, B and C, in that order; its id. */
async function makeCollection(page: Page, scratch: string, name: string): Promise<number> {
    await openFolder(page, scratch);
    await fromItemMenu(page, `${scratch}/A.jpg`, 'collection', 'organise');
    await dialog(page).locator('input[name="name"]').fill(name);
    const made = page.waitForResponse((r) => r.request().method() === 'POST' && /\/collections$/.test(r.url()));
    await press(page, dialog(page).locator('button.primary'));
    const id = ((await (await made).json()) as { id: number }).id;
    await expect(dialog(page)).toHaveCount(0);

    for (const file of ['B.jpg', 'C.jpg']) {
        await fromItemMenu(page, `${scratch}/${file}`, 'collection', 'organise');
        const added = page.waitForResponse((r) => r.url().endsWith(`/collections/${id}/items`));
        await press(page, dialog(page).locator('.collection-pick', { hasText: name }));
        await added;
        await expect(dialog(page)).toHaveCount(0);
    }
    await page.goto(`./?col=${id}`);
    await expect(page.locator('.collection-name')).toHaveText(name);
    return id;
}

async function order(page: Page): Promise<string[]> {
    return (await tiles(page).evaluateAll((els) => els.map((el) => el.getAttribute('data-path') ?? ''))).map(
        (path) => path.split('/').pop() ?? '',
    );
}

test.describe('@desktop collections', () => {
    // Other tests' toasts would lie over the taps (quietToasts, fixtures/test.ts).
    test.beforeEach(async ({ page }) => quietToasts(page));
    test('a collection is made, listed in its order, opened in the viewer, reordered and given a cover', async ({
        page,
        scratch,
    }, testInfo) => {
        await makeCollection(page, scratch, nameOf(testInfo));
        await expect.poll(() => order(page)).toEqual(['A.jpg', 'B.jpg', 'C.jpg']);
        await expect(page.locator('.collection-head .summary')).toContainText('3 files');

        // The viewer steps through the collection's files.
        await press(page, item(page, `${scratch}/A.jpg`).locator('.item-link').first());
        const viewer = page.locator('dialog.viewer[open]');
        await expect(viewer.locator('.viewer-title strong')).toHaveText('A.jpg');
        await page.keyboard.press('Escape');
        await expect(viewer).toHaveCount(0);

        const moved = page.waitForResponse((r) => /\/order$/.test(r.url()));
        await fromItemMenu(page, `${scratch}/C.jpg`, 'collectionUp');
        await moved;
        await expect.poll(() => order(page)).toEqual(['A.jpg', 'C.jpg', 'B.jpg']);

        await fromItemMenu(page, `${scratch}/C.jpg`, 'collectionCover');
        await expect(page.locator('img.collection-cover')).toHaveAttribute('src', /C\.jpg/);

        // Kept by the server: the same after a reload.
        await page.reload();
        await expect.poll(() => order(page)).toEqual(['A.jpg', 'C.jpg', 'B.jpg']);
        await expect(page.locator('img.collection-cover')).toHaveAttribute('src', /C\.jpg/);
    });
});

test.describe('@desktop-only collection drags', () => {
    // Other tests' toasts would lie over the taps (quietToasts, fixtures/test.ts).
    test.beforeEach(async ({ page }) => quietToasts(page));
    test('a file dragged onto another goes before it', async ({ page, scratch }, testInfo) => {
        await makeCollection(page, scratch, nameOf(testInfo));

        const moved = page.waitForResponse((r) => /\/order$/.test(r.url()));
        await item(page, `${scratch}/C.jpg`).dragTo(item(page, `${scratch}/A.jpg`));
        await moved;

        await expect.poll(() => order(page)).toEqual(['C.jpg', 'A.jpg', 'B.jpg']);
        await page.reload();
        await expect.poll(() => order(page)).toEqual(['C.jpg', 'A.jpg', 'B.jpg']);
    });
});

// Pairs and stacks (picture-stacks.md): a RAW file and its JPEG, a Live Photo, shown as one tile with a stack mark;
// the viewer shows each file of the stack; deleting the tile deletes all its files. On phones and a desktop, each in a
// scratch folder of its own.
import type { Page } from '@playwright/test';
import fs from 'node:fs';
import path from 'node:path';
import { expect, item, openFolder, quietScans, quietToasts, test } from '../fixtures/test';
import { library, repo } from '../paths';
import { tapWhenSettled } from '../fixtures/touch';

const samples = path.join(repo, 'tests/samples/formats');
const pair = ['IMG_0001.DNG', 'IMG_0001.JPG'];
const live = ['IMG_0002.HEIC', 'IMG_0002.MOV'];

/**
 * Copies the pairs of the format samples into the scratch folder, and lists it; other tests' scans and toasts don't
 * move or cover the tiles meanwhile.
 */
async function openPairs(page: Page, scratch: string): Promise<void> {
    await quietScans(page);
    await quietToasts(page);
    for (const name of [...pair, ...live]) fs.copyFileSync(path.join(samples, name), path.join(library, scratch, name));
    await openFolder(page, scratch);
}

/** Taps (or clicks) `locator` once the page is still. */
async function press(page: Page, locator: ReturnType<Page['locator']>, touch: boolean): Promise<void> {
    if (touch) await tapWhenSettled(page, locator);
    else await locator.click(); // mouse: the desktop project has no touch screen
}

test.describe('@desktop pairs and stacks', () => {
    test('a RAW file and its JPEG, and a Live Photo, each show as one tile with a stack mark', async ({
        page,
        scratch,
    }) => {
        await openPairs(page, scratch);

        await expect(item(page, `${scratch}/IMG_0001.JPG`).locator('.stack-mark')).toHaveText('2');
        await expect(item(page, `${scratch}/IMG_0001.DNG`)).toHaveCount(0);
        const livePhoto = item(page, `${scratch}/IMG_0002.HEIC`);
        await expect(livePhoto.locator('.stack-mark')).toHaveAttribute('title', /Live Photo/);
        await expect(item(page, `${scratch}/IMG_0002.MOV`)).toHaveCount(0);
        // The other files stay on their own.
        await expect(item(page, `${scratch}/A.jpg`).locator('.stack-mark')).toHaveCount(0);
    });

    test('the viewer shows each file of a stack', async ({ page, scratch, hasTouch }) => {
        await openPairs(page, scratch);
        await press(page, item(page, `${scratch}/IMG_0001.JPG`).locator('.item-link').first(), hasTouch);
        const viewer = page.locator('dialog.viewer[open]');
        await expect(viewer.locator('.viewer-title strong')).toHaveText('IMG_0001.JPG');
        const parts = viewer.locator('.stack-part');
        await expect(parts).toHaveText(['JPG', 'DNG']);

        await press(page, parts.nth(1), hasTouch);
        await expect(viewer.locator('.viewer-title strong')).toHaveText('IMG_0001.DNG');
        await expect(parts.nth(1)).toHaveAttribute('aria-pressed', 'true');
    });

    test('deleting a stack deletes all its files, and the dialog names them', async ({ page, scratch, hasTouch }) => {
        await openPairs(page, scratch);
        const tile = item(page, `${scratch}/IMG_0001.JPG`);
        await press(page, tile.locator('.item-menu-button'), hasTouch);
        const entry = page.locator('.item-menu[role="menu"] [data-entry="delete"]');
        await press(page, entry, hasTouch);
        const dialog = page.locator('dialog.sheet[open]');
        await expect(dialog).toContainText('IMG_0001.JPG');
        await expect(dialog).toContainText('IMG_0001.DNG');
        await press(page, dialog.getByRole('button', { name: 'Delete', exact: true }), hasTouch);

        await expect(tile).toHaveCount(0);
        await expect(item(page, `${scratch}/IMG_0001.DNG`)).toHaveCount(0);
        expect(fs.existsSync(path.join(library, scratch, 'IMG_0001.DNG'))).toBe(false);
        await expect(item(page, `${scratch}/IMG_0002.HEIC`)).toBeVisible();
    });
});

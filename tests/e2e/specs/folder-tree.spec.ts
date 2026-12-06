// The folder tree (agents/docs/features/folder-tree.md): the sidebar's Folders section where the sidebar is a column,
// a sheet opened from the location bar where it is a drawer (phones); the folder listed revealed and marked; a drop on
// a folder of the tree moves there (desktop).
import fs from 'node:fs';
import path from 'node:path';
import { expect, item, openFolder, test } from '../fixtures/test';
import { expectFitsScreen, expectTapTargets } from '../fixtures/layout';
import { library } from '../paths';

test('the tree shows the folder listed and opens another one', async ({ page }) => {
    await openFolder(page, 'Photos/2025 Mountains');
    const button = page.locator('button.location-tree');
    let tree = page.locator('#sidebar sfe-folder-tree');
    if (await button.isVisible()) {
        await button.tap();
        tree = page.locator('dialog.folder-tree-sheet[open] sfe-folder-tree');
    } else {
        const toggle = page.locator('.sidebar-toggle');
        if ((await toggle.getAttribute('aria-expanded')) !== 'true') await toggle.tap();
    }

    const current = tree.locator('.tree-row.current');
    await expect(current).toHaveText('2025 Mountains');
    await expect(tree.locator('.tree-link[aria-level="2"]', { hasText: 'Photos' })).toHaveAttribute(
        'aria-expanded',
        'true',
    );
    await expectFitsScreen(page);
    if (await button.isVisible()) await expectTapTargets(page, 'dialog.folder-tree-sheet[open]');

    await tree.locator('.tree-link[aria-level="2"]', { hasText: 'Music' }).tap();

    await expect.poll(() => new URL(page.url()).searchParams.get('path')).toBe('Music');
    await expect(page.locator('dialog.folder-tree-sheet[open]')).toHaveCount(0);
});

test.describe('@desktop-only tree', () => {
    test('a file dropped on a folder of the tree moves there, and the keys open folders', async ({ page, scratch }) => {
        await openFolder(page, scratch);
        const tree = page.locator('#sidebar sfe-folder-tree');
        const own = tree.locator('.tree-row.current');
        await expect(own).toHaveText(path.basename(scratch));

        // The keys: → opens the folder listed in the tree, ↓ goes to its sub-folder.
        await own.locator('.tree-link').focus();
        await page.keyboard.press('ArrowRight');
        const inside = tree.locator('.tree-row', { hasText: 'Inside' });
        await expect(inside).toBeVisible();
        await page.keyboard.press('ArrowDown');
        await expect(inside.locator('.tree-link')).toBeFocused();

        await item(page, `${scratch}/A.jpg`).dragTo(inside);

        await expect(item(page, `${scratch}/A.jpg`)).toHaveCount(0);
        await expect.poll(() => fs.existsSync(path.join(library, scratch, 'Inside', 'A.jpg'))).toBe(true);
    });
});

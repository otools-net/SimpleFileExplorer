// Library health on a phone (agents/docs/features/library-health.md): the ⋮ menu opens the page, which counts its
// searches and fits the screen; a search opens in the listing, where its file goes to the trash as usual.
import type { Page } from '@playwright/test';
import fs from 'node:fs';
import path from 'node:path';
import { expect, item, openFolder, test } from '../fixtures/test';
import { expectFitsScreen, expectNothingCut, expectTapTargets } from '../fixtures/layout';
import { tapWhenSettled } from '../fixtures/touch';
import { library } from '../paths';

const menu = '.item-menu[role="menu"]';
const dialog = (page: Page) => page.locator('dialog.sheet[open]');
const check = (page: Page, id: string) => page.locator(`.health-check[data-check="${id}"]`);

test.describe('library health', () => {
    test('the menu opens the page, a search opens in the listing and its file goes to the trash', async ({
        page,
        scratch,
    }) => {
        const junk = `${scratch}/report.tmp`;
        fs.writeFileSync(path.join(library, junk), 'left behind');
        // Listed, the folder is indexed in the background (scan as you go): the search finds the file once it is.
        await openFolder(page, scratch);
        await expect(async () => {
            await page.goto(`./?path=${encodeURIComponent(scratch)}&q=health%3Atemp`);
            await expect(item(page, junk)).toBeVisible({ timeout: 1000 });
        }).toPass({ timeout: 20_000 });

        await page.getByRole('button', { name: 'More', exact: true }).tap();
        await page.locator('sfe-main-menu #menu').getByRole('menuitem', { name: 'Library health' }).tap();
        await expect(page).toHaveURL(/\/health$/);
        await expect(check(page, 'big').locator('.health-count')).not.toHaveClass(/pending/, { timeout: 30_000 });
        await expect(check(page, 'temp').locator('.health-count')).toHaveText(/^\s*[1-9]/);
        await expectFitsScreen(page);
        await expectNothingCut(page, 'main.health');
        await expectTapTargets(page, 'main.health');

        await check(page, 'temp').locator('.health-check-link').tap();
        await expect(page).toHaveURL(/q=health(:|%3A)temp/);
        await tapWhenSettled(page, item(page, junk).locator('.item-menu-button'));
        await page.locator(`${menu} [data-entry="delete"]`).tap();
        await dialog(page).getByRole('button', { name: 'Delete', exact: true }).tap();
        await expect(item(page, junk)).toHaveCount(0);
    });
});

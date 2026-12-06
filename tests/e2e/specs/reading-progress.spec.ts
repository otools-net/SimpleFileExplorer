// Reading progress (agents/docs/features/watched-and-resume.md, "Documents"), on phones and a computer: a PDF that
// the account stopped part-way shows a bar on its tile and opens at that page, and the dashboard's Continue card
// lists it and opens it there again.
import fs from 'node:fs';
import path from 'node:path';
import type { Page } from '@playwright/test';
import { expect, item, openFolder, test } from '../fixtures/test';
import { expectNothingCut } from '../fixtures/layout';
import { library } from '../paths';

const headers = { 'X-SFE-Request': '1' };
const viewer = 'dialog.viewer[open]';

/** A PDF of three pages in this test's scratch folder: a new file, never read (the workers share one account). */
function scratchPdf(scratch: string): string {
    fs.copyFileSync(path.join(library, 'Documents/Hut handbook.pdf'), path.join(library, scratch, 'Handbook.pdf'));
    return `${scratch}/Handbook.pdf`;
}

/** The account stopped at `page` of `file`, kept through the API as the reader would report it. */
async function stoppedAt(page: Page, file: string, at: number): Promise<void> {
    const saved = await page.request.put('api/v1/me/playback', {
        data: { path: file, position: at, duration: 3 },
        headers,
    });
    expect(saved.ok(), await saved.text()).toBe(true);
}

test.describe('@desktop reading progress', () => {
    test('a PDF opens where the account stopped, and Continue leads back to it', async ({ page, scratch }) => {
        const file = scratchPdf(scratch);
        await stoppedAt(page, file, 2);
        await openFolder(page, scratch);
        await expect(item(page, file).locator('.playback-bar')).toBeVisible();

        await item(page, file).locator('.item-link').first().click();
        const status = page.locator(`${viewer} sfe-pdf-view [data-page-status]`);
        await expect(status).toHaveText('Page 2 of 3');
        // pdf.js goes on reading the other pages' sizes after it shows the first: closing it before then logs
        // "Transport destroyed" (seen on WebKit).
        await expect(page.locator(`${viewer} sfe-pdf-view canvas`).first()).toBeVisible();
        await page.waitForTimeout(1000);
        await page.keyboard.press('Escape');
        await expect(page.locator(viewer)).toHaveCount(0);

        await page.goto('./dashboard');
        const entry = page.locator(`.dashboard-continue[data-continue="${file}"]`);
        await expect(entry).toContainText('Page 2 of 3');
        await expectNothingCut(page, '.continue-widget');
        await entry.locator('a').click();
        await expect(status).toHaveText('Page 2 of 3');
    });
});

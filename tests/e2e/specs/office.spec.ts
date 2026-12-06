// Office documents (office-previews.md): a Word document read in the viewer as its pages look, the other documents
// shown by the thumbnail their program saved in them, in the listing and the viewer. On phones and a desktop, each in
// a scratch folder of its own.
import type { Page } from '@playwright/test';
import fs from 'node:fs';
import path from 'node:path';
import { expect, item, openFolder, quietScans, quietToasts, test } from '../fixtures/test';
import { library, repo } from '../paths';
import { tapWhenSettled } from '../fixtures/touch';

const samples = path.join(repo, 'tests/samples/formats');
const documents = ['report.docx', 'budget.xlsx', 'letter.odt', 'slides.pptx'];

/** Copies the office samples into the scratch folder, and lists it. */
async function openDocuments(page: Page, scratch: string): Promise<void> {
    await quietScans(page);
    await quietToasts(page);
    for (const name of documents) fs.copyFileSync(path.join(samples, name), path.join(library, scratch, name));
    await openFolder(page, scratch);
}

/**
 * Opens `name` in the viewer from its tile, once the viewer is there: a tap before it is follows the link to the
 * document's page in a new tab (seen on WebKit, whose first render comes later).
 */
async function open(page: Page, scratch: string, name: string, touch: boolean): Promise<void> {
    await expect(page.locator('dialog.viewer')).toBeAttached();
    const link = item(page, `${scratch}/${name}`).locator('.item-link').first();
    if (touch) await tapWhenSettled(page, link);
    else await link.click();
    await expect(page.locator('dialog.viewer[open] .viewer-title strong')).toHaveText(name);
}

test.describe('@desktop office documents', () => {
    test('a Word document reads in the viewer, its link opening in a tab of its own', async ({
        page,
        scratch,
        hasTouch,
    }) => {
        await openDocuments(page, scratch);
        await open(page, scratch, 'report.docx', hasTouch);

        const view = page.locator('dialog.viewer[open] sfe-word-view');
        await expect(view).toContainText('Mountain hut report', { timeout: 20_000 });
        await expect(view.locator('table')).toContainText('Summit');
        await expect(view.locator('a', { hasText: "The hut's page" })).toHaveAttribute('target', '_blank');
        await expect(view.locator('script, iframe')).toHaveCount(0);
        // The document's own links are its text, sized as it says: the check of the app's tap targets leaves them.
        await page.keyboard.press('Escape');
        await expect(page.locator('dialog.viewer[open]')).toHaveCount(0);
    });

    test('@ffmpeg the other documents show the thumbnail they hold, in the listing and the viewer', async ({
        page,
        scratch,
        hasTouch,
    }) => {
        test.skip(
            !process.env.SFE_E2E_FFMPEG,
            'no ffmpeg: set SFE_E2E_FFMPEG (or SFE_TEST_FFMPEG), or put it on the PATH',
        );
        await openDocuments(page, scratch);
        const loaded = (img: HTMLImageElement) => img.complete && img.naturalWidth > 0;
        for (const name of documents) {
            const tile = item(page, `${scratch}/${name}`);
            const preview = tile.locator('img').first();
            // Previews below the fold load once scrolled to (phones).
            await tile.scrollIntoViewIfNeeded();
            await expect.poll(() => preview.evaluate(loaded), { timeout: 30_000, message: name }).toBe(true);
        }

        await open(page, scratch, 'slides.pptx', hasTouch);
        const view = page.locator('dialog.viewer[open] sfe-office-thumbnail-view');
        await expect.poll(() => view.locator('img').evaluate(loaded), { timeout: 30_000 }).toBe(true);
        await expect(view.getByRole('link', { name: 'Download' })).toBeVisible();
    });
});

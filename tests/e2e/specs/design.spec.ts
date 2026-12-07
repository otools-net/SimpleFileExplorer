// Design files (design-files.md): Photoshop, Illustrator and EPS files show the picture SFE takes out of them, in
// the listing and the viewer; an SVG drawing keeps its text view. On phones and a desktop, each in a scratch folder
// of its own.
import type { Page } from '@playwright/test';
import fs from 'node:fs';
import path from 'node:path';
import { expect, item, openFolder, quietScans, quietToasts, test } from '../fixtures/test';
import { library, repo } from '../paths';
import { tapWhenSettled } from '../fixtures/touch';

const samples = path.join(repo, 'tests/samples/formats');
const files = ['poster.psd', 'artwork.ai', 'logo.eps', 'drawing.svg'];

/** Copies the design samples into the scratch folder, and lists it. */
async function openDesigns(page: Page, scratch: string): Promise<void> {
    await quietScans(page);
    await quietToasts(page);
    for (const name of files) fs.copyFileSync(path.join(samples, name), path.join(library, scratch, name));
    await openFolder(page, scratch);
}

async function open(page: Page, scratch: string, name: string, touch: boolean): Promise<void> {
    await expect(page.locator('dialog.viewer')).toBeAttached();
    const link = item(page, `${scratch}/${name}`).locator('.item-link').first();
    if (touch) await tapWhenSettled(page, link);
    else await link.click(); // mouse: the desktop project has no touch screen
    await expect(page.locator('dialog.viewer[open] .viewer-title strong')).toHaveText(name);
}

const loaded = (img: HTMLImageElement) => img.complete && img.naturalWidth > 0;

test.describe('@desktop design files', () => {
    // The listing asks for the SVG drawing's thumbnail: an ffmpeg without librsvg (many Windows builds) makes none,
    // and the browser logs the 404 as it does for an office document without a thumbnail.
    test.use({ allowedErrors: /404.*\/api\/v1\/thumbnails\/.*drawing\.svg$/ });

    test('@ffmpeg Photoshop, Illustrator and EPS files show their picture in the listing and the viewer', async ({
        page,
        scratch,
        hasTouch,
    }) => {
        test.skip(
            !process.env.SFE_E2E_FFMPEG,
            'no ffmpeg: set SFE_E2E_FFMPEG (or SFE_TEST_FFMPEG), or put it on the PATH',
        );
        await openDesigns(page, scratch);
        for (const name of ['poster.psd', 'artwork.ai', 'logo.eps']) {
            const tile = item(page, `${scratch}/${name}`);
            await tile.scrollIntoViewIfNeeded();
            const preview = tile.locator('img').first();
            await expect.poll(() => preview.evaluate(loaded), { timeout: 30_000, message: name }).toBe(true);
        }

        await open(page, scratch, 'poster.psd', hasTouch);
        const view = page.locator('dialog.viewer[open] sfe-design-view');
        const picture = view.locator('img');
        await expect.poll(() => picture.evaluate(loaded), { timeout: 30_000 }).toBe(true);
        // The server's picture of the document, its composite at its own size: not the thumbnail.
        await expect(picture).toHaveAttribute('src', /api\/v1\/pictures\//);
        expect(await picture.evaluate((img: HTMLImageElement) => img.naturalWidth)).toBe(64);
        await expect(view.getByRole('link', { name: 'Download' })).toBeVisible();
        await page.keyboard.press('Escape');
        await expect(page.locator('dialog.viewer[open]')).toHaveCount(0);
    });

    test('an SVG drawing still opens as its text', async ({ page, scratch, hasTouch }) => {
        await openDesigns(page, scratch);
        await open(page, scratch, 'drawing.svg', hasTouch);

        await expect(page.locator('dialog.viewer[open] sfe-design-view')).toHaveCount(0);
        await expect(page.locator('dialog.viewer[open]')).toContainText('viewBox', { timeout: 20_000 });
    });
});

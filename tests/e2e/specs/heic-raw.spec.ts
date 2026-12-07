// HEIC and camera RAW pictures (heic-and-raw.md) open in the viewer as the JPEG the server makes of them, turned the
// right way, on phones and a desktop. The HEIC part needs ffmpeg (`@ffmpeg`), the RAW part doesn't.
import { expect, item, openFolder, quietToasts, test } from '../fixtures/test';
import { press } from '../fixtures/touch';

const folder = 'Camera formats';

/** Opens the picture from its tile and waits for the viewer's picture (not its thumbnail) to be drawn. */
async function openPicture(page: import('@playwright/test').Page, name: string) {
    await openFolder(page, folder);
    await press(page, item(page, `${folder}/${name}`).locator('.item-link').first());
    const picture = page.locator('dialog.viewer[open] img[src*="api/v1/pictures/"]');
    await expect(picture).toBeVisible({ timeout: 30_000 });
    await expect
        .poll(() => picture.evaluate((img: HTMLImageElement) => img.naturalWidth), { timeout: 30_000 })
        .toBeGreaterThan(0);
    return picture;
}

const size = (img: HTMLImageElement) => [img.naturalWidth, img.naturalHeight];

test.describe('@desktop HEIC and RAW pictures', () => {
    // Other tests' toasts would lie over the taps (quietToasts, fixtures/test.ts).
    test.beforeEach(async ({ page }) => quietToasts(page));
    // The folder holds every format sample: the SVG drawing has no thumbnail (design.spec.ts).
    test.use({ allowedErrors: /404.*\/api\/v1\/thumbnails\/.*drawing\.svg$/ });

    test('a RAW file shows its preview turned upright, marked RAW', async ({ page }) => {
        await openFolder(page, folder);
        await expect(item(page, `${folder}/preview.dng`).locator('.preview-marks .badge')).toHaveText('RAW');

        const picture = await openPicture(page, 'preview.dng');

        // The camera's 160×120 preview, held a quarter turn: shown 120×160 (the browser follows its EXIF block).
        expect(await picture.evaluate(size)).toEqual([120, 160]);
        await expect(page.locator('dialog.viewer[open] .raw-mark')).toHaveText('RAW');
    });

    test('@ffmpeg a HEIC grid shows put together and turned', async ({ page }) => {
        test.skip(
            !process.env.SFE_E2E_FFMPEG,
            'no ffmpeg: set SFE_E2E_FFMPEG (or SFE_TEST_FFMPEG), or put it on the PATH',
        );

        const picture = await openPicture(page, 'grid-rotated.heic');

        expect(await picture.evaluate(size)).toEqual([90, 120]);
        await expect(page.locator('dialog.viewer[open] .raw-mark')).toHaveCount(0);
    });
});

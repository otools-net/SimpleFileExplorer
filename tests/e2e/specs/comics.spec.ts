// Comic books (agents/docs/features/comic-reader.md), on phones and a computer: a CBZ read in the viewer page by page,
// turned by a key or a tap on the side; its first page as its tile's picture; where the account stopped kept as a
// PDF's page; a folder of pictures read as a comic on a page of its own, its pages in their natural order.
import fs from 'node:fs';
import path from 'node:path';
import type { Locator, Page } from '@playwright/test';
import { expect, item, openFolder, quietScans, quietToasts, test } from '../fixtures/test';
import { tapWhenSettled } from '../fixtures/touch';
import { library, repo } from '../paths';

const headers = { 'X-SFE-Request': '1' };
const viewer = 'dialog.viewer[open]';
const loaded = (img: HTMLImageElement) => img.complete && img.naturalWidth > 0;

/** The comic sample (5 pages in chapter folders) in this test's scratch folder, a new file never read. */
function scratchComic(scratch: string): string {
    fs.copyFileSync(path.join(repo, 'tests/samples/archives/comic.cbz'), path.join(library, scratch, 'Issue 1.cbz'));
    return `${scratch}/Issue 1.cbz`;
}

/** Turns to the next page: → with a keyboard, a tap on the right third of the stage on a phone. */
async function next(page: Page, stage: Locator, touch: boolean): Promise<void> {
    if (!touch) {
        await page.keyboard.press('ArrowRight');
        return;
    }
    const box = (await stage.boundingBox())!;
    await page.touchscreen.tap(box.x + box.width - 20, box.y + box.height / 2);
}

test.describe('@desktop comic books', () => {
    test('a comic book reads page by page in the viewer, and opens again where the account stopped', async ({
        page,
        scratch,
        hasTouch,
    }) => {
        await quietScans(page);
        await quietToasts(page);
        const file = scratchComic(scratch);
        await openFolder(page, scratch);
        await expect(page.locator('dialog.viewer')).toBeAttached();
        const link = item(page, file).locator('.item-link').first();
        if (hasTouch) await tapWhenSettled(page, link);
        else await link.click(); // mouse: the desktop's path, a tap above

        const view = page.locator(`${viewer} sfe-comic-view`);
        const status = view.locator('[data-page-status]');
        const stage = view.locator('[data-comic-stage]');
        await expect(status).toHaveText('Page 1 of 5', { timeout: 20_000 });
        const picture = view.locator('.comic-spread img').first();
        await expect.poll(() => picture.evaluate(loaded)).toBe(true);
        // Chapter 1/Page 1, the cover: the only page of 60 × 90.
        expect(await picture.evaluate((img: HTMLImageElement) => img.naturalHeight)).toBe(90);

        await next(page, stage, hasTouch);
        await expect(status).toHaveText('Page 2 of 5');
        await next(page, stage, hasTouch);
        await expect(status).toHaveText('Page 3 of 5');
        await expect(picture).toHaveAttribute('alt', 'Page 10.png');
        await page.keyboard.press('Escape');
        await page.keyboard.press('Escape');
        await expect(page.locator(viewer)).toHaveCount(0);

        // Kept on the account, as a PDF's page: the next opening starts there.
        await expect
            .poll(async () => {
                const answer = await page.request.get('api/v1/me/playback/continue', { headers });
                return ((await answer.json()) as { items: { path: string }[] }).items.map((entry) => entry.path);
            })
            .toContain(file);
        await page.reload();
        await expect(page.locator('dialog.viewer')).toBeAttached();
        const again = item(page, file).locator('.item-link').first();
        if (hasTouch) await tapWhenSettled(page, again);
        else await again.click(); // mouse: the desktop's path, a tap above
        await expect(status).toHaveText('Page 3 of 5', { timeout: 20_000 });
    });

    test('@ffmpeg a comic book shows its first page as its picture in the listing', async ({ page, scratch }) => {
        test.skip(
            !process.env.SFE_E2E_FFMPEG,
            'no ffmpeg: set SFE_E2E_FFMPEG (or SFE_TEST_FFMPEG), or put it on the PATH',
        );
        await quietScans(page);
        const file = scratchComic(scratch);
        await openFolder(page, scratch);

        await item(page, file).scrollIntoViewIfNeeded();
        const preview = item(page, file).locator('img').first();
        await expect.poll(() => preview.evaluate(loaded), { timeout: 30_000 }).toBe(true);
        expect(await preview.evaluate((img: HTMLImageElement) => img.naturalWidth)).toBe(60);
    });

    test('a folder of pictures reads as a comic, its pages in their natural order', async ({
        page,
        scratch,
        hasTouch,
    }) => {
        const folder = path.join(library, scratch, 'Scans');
        fs.mkdirSync(folder);
        const still = path.join(repo, 'tests/samples/media/testsrc-64x48-still.png');
        for (const name of ['page 10.png', 'page 2.png', 'page 1.png']) fs.copyFileSync(still, path.join(folder, name));
        fs.writeFileSync(path.join(folder, 'notes.txt'), 'Not a page.');

        await page.goto(`./view?${new URLSearchParams({ path: `${scratch}/Scans`, asComic: '1' })}`);
        const view = page.locator('sfe-comic-view');
        const status = view.locator('[data-page-status]');
        await expect(status).toHaveText('Page 1 of 3', { timeout: 20_000 });
        const picture = view.locator('.comic-spread img').first();
        await expect(picture).toHaveAttribute('alt', 'page 1.png');
        await next(page, view.locator('[data-comic-stage]'), hasTouch);
        await expect(picture).toHaveAttribute('alt', 'page 2.png');
        await next(page, view.locator('[data-comic-stage]'), hasTouch);
        await expect(picture).toHaveAttribute('alt', 'page 10.png');
        await expect.poll(() => picture.evaluate(loaded)).toBe(true);
    });
});

// Similar pictures (similar-pictures.md): a picture made smaller is grouped with the original on the page of
// Administration › Duplicates & moves, which fits a phone, and the copy can be removed from there. `@ffmpeg`: the
// fingerprints are made from thumbnails, which need ffmpeg. The test signs in as an administrator of its own: each
// search it starts ends with a toast to the account that started it, which as `admin` covered other tests' pages.
import fs from 'node:fs';
import path from 'node:path';
import { expectFitsScreen, expectTapTargets } from '../fixtures/layout';
import { expect, test } from '../fixtures/test';
import { library, repo } from '../paths';
import { press } from '../fixtures/touch';
import { signInAsOwnAdministrator } from '../fixtures/accounts';

const headers = { 'X-SFE-Request': '1' };
const samples = path.join(repo, 'tests/samples/media');

test.describe('@ffmpeg @desktop similar pictures', () => {
    test.skip(!process.env.SFE_E2E_FFMPEG, 'no ffmpeg: set SFE_E2E_FFMPEG (or SFE_TEST_FFMPEG), or put it on the PATH');
    // Other tests' scratch folders come and go while the page lists the whole library: their thumbnails can 404.
    test.use({ allowedErrors: /status of 404/ });

    test('a copy is grouped with its original, and can be removed', async ({ page, scratch, isMobile }, testInfo) => {
        // The first run fingerprints every picture of the library (and makes their thumbnails).
        test.setTimeout(240_000);
        fs.copyFileSync(path.join(samples, 'mandelbrot-640x480.jpg'), path.join(library, scratch, 'zoom.jpg'));
        fs.copyFileSync(path.join(samples, 'mandelbrot-320x240.jpg'), path.join(library, scratch, 'zoom small.jpg'));
        const copy = `${scratch}/zoom small.jpg`;
        await signInAsOwnAdministrator(page, `similar-${testInfo.project.name}-${Date.now() % 1_000_000}`);
        await page.goto('./');
        // Scanned, fingerprinted and compared; again until this test's pictures are in (other tests run the same
        // tasks meanwhile).
        await expect
            .poll(
                async () => {
                    await page.request.post('api/v1/scan', { data: { path: scratch }, headers });
                    await page.request.post('api/v1/tasks/pictureHashes/start', { headers });
                    await page.request.post('api/v1/similar-pictures', { headers });
                    const found = await (await page.request.get('api/v1/similar-pictures', { headers })).json();
                    return found.groups.some((g: { pictures: { file: { path: string } }[] }) =>
                        g.pictures.some((p) => p.file.path === copy),
                    );
                },
                { timeout: 200_000, intervals: [2000] },
            )
            .toBe(true);

        await page.goto('./admin?section=tracking&page=pictures');
        // The duplicates' panel, hidden, lists the copies of the other devices' runs too.
        const panel = page.locator('#tracking-panel-pictures');
        // Inner locators of `has` are looked for inside the outer one: from the page, not from the panel again.
        const link = page.locator(`a.tracking-name[href$="${scratch}/zoom%20small.jpg"]`);
        const group = panel.locator('section.tracking-group', { has: link });
        await expect(group).toBeVisible();
        await expect(group.locator('.tracking-match.reference')).toHaveCount(1);
        const row = panel.locator('li.tracking-row', { has: link });
        await expect(row.locator('.tracking-match')).toContainText('% alike');
        if (isMobile) {
            await expectFitsScreen(page);
            await expectTapTargets(page, 'main');
        }

        await press(page, row.getByRole('button', { name: 'Remove', exact: true }));
        // The other devices' runs put their copies in the group too, and remove them when they end: keep this run's.
        const keep = row.locator('select.tracking-keep');
        if (await keep.count()) await keep.selectOption(`${scratch}/zoom.jpg`);
        await press(page, row.getByRole('button', { name: 'Move to trash' }));
        await expect(page.locator('.toast', { hasText: 'is in the trash' })).toBeVisible();
        await expect(row).toHaveCount(0);
        expect(fs.existsSync(path.join(library, copy))).toBe(false);
    });
});

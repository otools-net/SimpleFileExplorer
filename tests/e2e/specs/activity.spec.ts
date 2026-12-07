// The activity (agents/docs/features/activity.md): a new file shows on the dashboard's Recently added card, and the ⋮
// menu opens the activity of the folder listed, which fits the screen and leads back to the folder. The server
// writes the activity about a second after the operation: the pages are read again until it is there.
import type { APIRequestContext, Page } from '@playwright/test';
import { expect, openFolder, test } from '../fixtures/test';
import { expectFitsScreen, expectNothingCut, expectTapTargets } from '../fixtures/layout';

const headers = { 'X-SFE-Request': '1' };

/**
 * Makes the file `name` in `folder` through the API. Not an upload through the API: every worker signs in as the same
 * account, and an upload under way shows on the others' dashboards and operations panels (UploadQueue.resume).
 */
async function newFile(request: APIRequestContext, folder: string, name: string): Promise<void> {
    const made = await request.post('api/v1/files/new-file', { data: { path: folder, name }, headers });
    expect(made.ok(), await made.text()).toBe(true);
}

/** The lines of the activity page that tell of `folder`. */
const linesOf = (page: Page, folder: string) => page.locator(`sfe-activity-line[data-path="${folder}"]`);

test.describe('activity', () => {
    test('a new file shows on the dashboard under Recently added', async ({ page, scratch }) => {
        await page.goto('./dashboard');
        await newFile(page.request, scratch, 'Made for the dashboard.txt');

        const card = page.locator('[data-widget="recentlyAdded"]');
        await expect(async () => {
            await page.goto('./dashboard');
            await expect(card.locator(`sfe-activity-line[data-path="${scratch}"]`)).toContainText(
                'Made for the dashboard.txt',
                { timeout: 1000 },
            );
        }).toPass({ timeout: 20_000 });
        await expectFitsScreen(page);
        await expectNothingCut(page, '.dashboard-page');
    });

    test("the menu opens the folder's activity, which fits the screen and leads back to the folder", async ({
        page,
        scratch,
    }) => {
        await page.request.post('api/v1/files/folders', { data: { path: scratch, name: 'Trip' }, headers });
        const renamed = await page.request.post('api/v1/files/rename', {
            data: { path: `${scratch}/A.jpg`, name: 'Beach.jpg' },
            headers,
        });
        expect(renamed.ok(), await renamed.text()).toBe(true);
        await openFolder(page, scratch);

        await page.getByRole('button', { name: 'More', exact: true }).tap();
        await page.locator('sfe-main-menu #menu').getByRole('menuitem', { name: 'Activity' }).tap();
        await expect(page).toHaveURL(/\/activity\?path=/);
        await expect(async () => {
            await page.reload();
            await expect(linesOf(page, scratch).and(page.locator('[data-kind="renamed"]'))).toContainText(
                'A.jpg to Beach.jpg',
                { timeout: 1000 },
            );
        }).toPass({ timeout: 20_000 });
        await expect(linesOf(page, scratch).and(page.locator('[data-kind="added"]'))).toContainText('Trip');
        await expect(page.locator('.activity-scope')).toContainText(scratch);
        await expectFitsScreen(page);
        await expectNothingCut(page, '.activity-page');
        await expectTapTargets(page, '.dashboard-topbar');

        await linesOf(page, scratch).first().locator('.activity-folder').tap();
        await expect(page.locator('sfe-listing')).toBeVisible();
        expect(new URL(page.url()).searchParams.get('path')).toBe(scratch);
    });
});

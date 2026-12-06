// The timeline view on a phone (agents/docs/features/timeline.md): the pictures and videos of a folder by month taken,
// the undated last, the day on the first picture of each day, the viewer stepping in that order, the scrubber going
// anywhere at once, the keys by month; and the dashboard's On this day card.
import fs from 'node:fs';
import path from 'node:path';
import type { Page } from '@playwright/test';
import { library, repo } from '../paths';
import { expect, openFolder, quietScans, test } from '../fixtures/test';

const viewer = (page: Page) => page.locator('dialog.viewer[open]');
const headings = (page: Page) => page.locator('.timeline-heading .timeline-month');

/** Two photos whose EXIF says when they were taken (tests/samples/photos): July 2024 and January 2023. */
function addDatedPhotos(scratch: string): void {
    const photos = path.join(repo, 'tests/samples/photos');
    fs.copyFileSync(path.join(photos, 'exif-gps-xmp.jpg'), path.join(library, scratch, 'Tram.jpg'));
    fs.copyFileSync(path.join(photos, 'exif-local-iptc.jpg'), path.join(library, scratch, 'Harbour.jpg'));
}

/**
 * Waits until the index holds the folder's five pictures: listing it indexes it in the background. No scan is
 * started: its panel would come into the other tests' pages (the shared administrator) and move their listings.
 */
async function waitForIndex(page: Page, folder: string): Promise<void> {
    await expect
        .poll(
            async () => {
                const answer = await page.request.get(`api/v1/timeline?path=${encodeURIComponent(folder)}`);
                const buckets = await answer.json();
                return `${buckets.months?.length} months, ${buckets.undated} undated`;
            },
            { timeout: 30_000 },
        )
        .toBe('2 months, 3 undated');
}

/**
 * Presses the layout buttons until the timeline is on: the Timeline button where it shows, else the one shown (a
 * phone shows only the active one, and each press moves on to the next layout).
 */
async function showTimeline(page: Page, isMobile = true): Promise<void> {
    const timeline = page.locator('.segmented button[aria-label="Timeline"]');
    const active = page.locator('.segmented button[aria-pressed="true"]');
    for (let presses = 0; presses < 4 && (await timeline.getAttribute('aria-pressed')) !== 'true'; presses++) {
        const before = await active.getAttribute('aria-label');
        const target = (await timeline.isVisible()) ? timeline : active;
        if (isMobile) await target.tap();
        else await target.click(); // mouse: the desktop project has no touch screen
        await expect(active).not.toHaveAttribute('aria-label', before ?? '');
    }
    await expect(timeline).toHaveAttribute('aria-pressed', 'true');
    await expect(page.locator('sfe-timeline')).toBeVisible();
}

test.describe('timeline', () => {
    test('shows the pictures by month taken, the undated last, and the viewer steps in that order', async ({
        page,
        scratch,
    }) => {
        await quietScans(page);
        addDatedPhotos(scratch);
        await openFolder(page, scratch);
        await waitForIndex(page, scratch);

        await showTimeline(page);

        await expect(headings(page)).toHaveText(['July 2024', 'January 2023', 'Without a date taken']);
        const tram = page.locator(`.timeline-cell:has([data-path="${scratch}/Tram.jpg"])`);
        await expect(tram.locator('.timeline-day')).toBeVisible();
        await tram.locator('.item-link').first().tap();
        await expect(viewer(page)).toContainText('Tram.jpg');
        await page.locator('.viewer-nav.next').tap();
        await expect(viewer(page)).toContainText('Harbour.jpg');
        await page.locator('.viewer-nav.next').tap();
        await expect(viewer(page)).toContainText('A.jpg');
        await page.locator('.viewer-nav.prev').tap();
        await expect(viewer(page)).toContainText('Harbour.jpg');
    });

    test('the scrubber goes to the end of a long timeline at once', async ({ page, isMobile }) => {
        await quietScans(page);
        await page.goto('./?path=Many%20photos');
        await expect(page.locator('sfe-listing [data-path]').first()).toBeVisible();
        await showTimeline(page);
        await expect(headings(page).first()).toHaveText('Without a date taken');

        const scrubber = page.locator('sfe-timeline-scrubber');
        const box = (await scrubber.boundingBox())!;
        // A press at the bar's bottom (on a phone, where the thumb was dragged to): made by script, as Playwright drags
        // no finger.
        const pointer = {
            button: 0,
            pointerId: 7,
            pointerType: isMobile ? 'touch' : 'mouse',
            clientY: box.y + box.height - 2,
        };
        await scrubber.dispatchEvent('pointerdown', pointer);
        await scrubber.dispatchEvent('pointerup', pointer);

        await expect.poll(() => page.evaluate(() => window.scrollY)).toBeGreaterThan(1000);
        await expect(page.locator('.timeline-cell article[data-path$="Photo 600.jpg"]')).toBeVisible();
    });

    test('@desktop the keys move by month', async ({ page, scratch, isMobile }) => {
        test.skip(isMobile, 'keys on a computer');
        await quietScans(page);
        addDatedPhotos(scratch);
        await openFolder(page, scratch);
        await waitForIndex(page, scratch);
        await showTimeline(page, isMobile);
        await expect(headings(page)).toHaveCount(3);

        await page.keyboard.press('.');

        await expect.poll(() => page.evaluate(() => window.scrollY)).toBeGreaterThan(0);
    });
});

test('the dashboard has an On this day card', async ({ page }) => {
    await page.goto('./dashboard');
    const card = page.locator('[data-widget="onThisDay"]');
    await expect(card).toBeVisible();
    await expect(card.locator('.on-this-day-year, .dashboard-card-note').first()).toBeVisible();
});

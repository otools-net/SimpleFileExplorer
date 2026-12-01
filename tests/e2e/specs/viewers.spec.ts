// The document viewers on a phone: each format opens by a tap from its folder, shows
// something, fits the screen, its fields don't make iOS zoom and its buttons are big enough for a finger.
import { expect, item, openFolder, test } from '../fixtures/test';
import { expectFitsScreen, expectNothingCut, expectNoZoomOnFocus, expectTapTargets } from '../fixtures/layout';

const documents: [file: string, view: string, allowed?: RegExp][] = [
    ['Documents/Packing list.txt', 'sfe-text-view'],
    ['Documents/Hiking guide.md', 'sfe-markdown-view'],
    ['Documents/Trip plan.json', 'sfe-json-view'],
    ['Documents/Huts.csv', 'sfe-csv-view'],
    ['Documents/Hut handbook.pdf', 'sfe-pdf-view'],
    // epub.js asks every book for Apple's optional display options (404 when it has none), and the book's pages are
    // in a frame that may not run scripts (by design: epub-reader.md).
    ['Documents/Hut stories.epub', 'sfe-epub-view', /status of 404|frame is sandboxed/],
    ['Documents/Mountain trip.zip', 'sfe-archive-view'],
    ['Videos/Holidays/Campfire.en.srt', 'sfe-subtitles-view'],
    // Ruffle in its frame of no origin: its files and the movie must be open to that frame (Cross-Origin-Resource-
    // Policy, SecurityHeaders): the status line names the SWF version only once the movie is read.
    ['Documents/Flash/Moon.swf', 'sfe-flash-view'],
];

for (const [file, view, allowed] of documents) {
    test.describe('document viewers', () => {
        test.use({ allowedErrors: allowed ?? null });
        test(`${file.split('/').pop()} (${view})`, async ({ page, browserName }) => {
            const folder = file.slice(0, file.lastIndexOf('/'));
            await openFolder(page, folder);
            await item(page, file).locator('.item-link').first().tap();
            const viewer = page.locator('dialog.viewer[open]');
            const shown = viewer.locator(view);
            await expect(shown).toBeVisible();
            // Something in it: text, a page drawn (PDF), a book's page (EPUB). Not the status line's words: a blank
            // book passed on them (found 2026-10-29: epub-document.ts, a resize before the first page was placed).
            test.fixme(
                view === 'sfe-flash-view' && browserName === 'webkit',
                "WebKit doesn't match 'self' in the frame of no origin: Ruffle's .wasm is refused (connect-src)",
            );
            if (view === 'sfe-flash-view')
                await expect(shown.locator('footer.text-status')).toContainText(/SWF \d+/, { timeout: 15_000 });
            const content =
                view === 'sfe-pdf-view'
                    ? 'canvas'
                    : view === 'sfe-epub-view'
                      ? '.epub-container iframe'
                      : view === 'sfe-flash-view'
                        ? 'iframe'
                        : null;
            await expect
                .poll(
                    () =>
                        shown.evaluate(
                            (element, content) =>
                                content
                                    ? !!element.querySelector(content)
                                    : [...element.children]
                                          .filter((child) => !child.matches('footer, [role=toolbar], .text-toolbar'))
                                          .some((child) => (child as HTMLElement).innerText.trim().length > 10),
                            content,
                        ),
                    { timeout: 15_000 },
                )
                .toBe(true);
            await page.waitForTimeout(500);
            await expectFitsScreen(page);
            await expectNothingCut(page);
            // Sliders take no typing: iOS doesn't zoom into them (the Flash view's volume).
            const typed = 'input:not([type=checkbox]):not([type=radio]):not([type=range])';
            await expectNoZoomOnFocus(page, `dialog.viewer[open] :is(${typed}, textarea, select)`);
            await expectTapTargets(page, 'dialog.viewer[open] :is(.viewer-bar, [class*=toolbar])');
        });
    });
}

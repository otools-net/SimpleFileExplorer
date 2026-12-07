// Branding (agents/docs/features/branding.md): the server's name, logo, colour and sign-in picture. The server's
// branding is shared by every spec running at once, so these specs answer the branding routes themselves (page.route)
// instead of changing it; the server's side is tested by Sfe.Tests/Branding.
import fs from 'node:fs';
import path from 'node:path';
import type { Page } from '@playwright/test';
import { expect, test } from '../fixtures/test';
import { expectFitsScreen, expectTapTargets } from '../fixtures/layout';
import { repo } from '../paths';

const LOGO = 'api/v1/branding/logo?v=1-1';
const BACKGROUND = 'api/v1/branding/background?v=2-2';
const PNG = fs.readFileSync(path.join(repo, 'tests/samples/media/testsrc-64x48-still.png'));
const BLUE = { color: '#2f6fe0', textColor: '#ffffff', ratio: 3.71, adjusted: false };
const BRANDING = {
    name: 'Family media',
    accent: { chosen: '#2f6fe0', dark: BLUE, light: { ...BLUE, ratio: 4.7 } },
    logo: LOGO,
    background: BACKGROUND,
};

/** The page gets `BRANDING` from the routes, as a server with that branding would answer. */
async function answerBranding(page: Page): Promise<void> {
    await page.route(/\/api\/v1\/branding$/, (route) => route.fulfill({ json: BRANDING }));
    await page.route(/\/branding\.css/, (route) =>
        route.fulfill({
            contentType: 'text/css',
            body: ":root:root { --accent: #2f6fe0; } :root:root[data-theme='light'] { --accent: #2f6fe0; }",
        }),
    );
    await page.route(/\/api\/v1\/branding\/(logo|background)\?/, (route) =>
        route.fulfill({ contentType: 'image/png', body: PNG }),
    );
}

test('the listing shows the server name, logo and colour, and the tab its name @desktop', async ({ page }) => {
    await answerBranding(page);
    await page.goto('./?path=');
    await expect(page.locator('sfe-listing [data-path]').first()).toBeVisible();

    await expect(page).toHaveTitle(/ – Family media$/);
    const accent = await page.evaluate(() => getComputedStyle(document.documentElement).getPropertyValue('--accent'));
    expect(accent.trim()).toBe('#2f6fe0');
    // Phones hide the brand of the listing's bar (the sidebar's button takes its place).
    const brand = page.locator('.topbar .brand');
    if (await brand.isVisible()) {
        await expect(brand.locator('.brand-name')).toHaveText('Family media');
        await expect(brand.locator('img.brand-logo')).toHaveAttribute('src', LOGO);
    }
});

test.describe('sign-in', () => {
    test.use({ storageState: { cookies: [], origins: [] }, allowedErrors: /status of 401/ });

    test('the sign-in page shows the logo, the name and the picture behind it @desktop', async ({ page }) => {
        await answerBranding(page);
        await page.goto('./login');
        const head = page.locator('.account-head');
        await expect(head.locator('.brand-name')).toHaveText('Family media');
        await expect(head.locator('img.brand-logo')).toHaveAttribute('src', LOGO);
        await expect(page.locator('sfe-login-page')).toHaveClass(/with-background/);
        const picture = await page.locator('sfe-login-page').evaluate((host) => getComputedStyle(host).backgroundImage);
        expect(picture).toContain('api/v1/branding/background?v=2-2');
        await expectFitsScreen(page);
    });
});

test.describe('administration', () => {
    // The SVG sent is refused (400): the browser logs it.
    test.use({ allowedErrors: /status of 400/ });

    test('the Branding page previews the shades, and refuses an SVG logo @desktop', async ({ page }) => {
        await page.addInitScript(() => localStorage.setItem('sfe.settings.level', 'server'));
        await page.goto('./admin?section=interface&page=branding');
        const field = page.locator('#setting-branding-accent');
        await expect(page.locator('sfe-branding-setup')).toBeVisible();
        await expectFitsScreen(page);
        await expectTapTargets(page, 'sfe-branding-setup');

        await field.fill('#1a237e');
        await expect(page.locator('[data-preview="dark"]')).toContainText('so SFE uses the lighter shade #5a61a2');
        await expect(page.locator('[data-preview="light"]')).toContainText('stands out on the light theme');

        const svg = Buffer.from('<svg xmlns="http://www.w3.org/2000/svg"><script>alert(1)</script></svg>');
        await page
            .locator('[data-picture="logo"] input[type="file"]')
            .setInputFiles({ name: 'logo.png', mimeType: 'image/png', buffer: svg });
        await expect(page.locator('[data-picture="logo"] [role="alert"]')).toContainText(
            "SVG pictures aren't accepted",
        );
        // Nothing saved: the field is put back as it was.
        await field.fill('');
    });
});

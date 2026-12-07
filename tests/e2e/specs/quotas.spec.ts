// Storage limits (agents/docs/features/quotas.md), on a computer and on phones: an account whose home folder is this
// test's scratch folder, limited to 1 MB, sees the limit on the sidebar's storage bar there, and an upload that
// doesn't fit is refused with the room left. Each test makes its own account (the projects run at once, and a home
// folder is the account's).
import { request, type Page } from '@playwright/test';
import { expect, openFolder, test } from '../fixtures/test';
import { auth, baseURL } from '../paths';
import { press } from '../fixtures/touch';

const headers = { 'X-SFE-Request': '1' };

/** A server administrator of its own (every right), signed in on `page`, its home `folder`. */
async function limitedAccount(page: Page, folder: string): Promise<void> {
    const name = `quota-${folder.split('/').pop()!.slice(0, 40)}`.toLowerCase();
    const password = `${name}-password-1`;
    const admin = await request.newContext({ baseURL, storageState: auth('admin'), extraHTTPHeaders: headers });
    const made = await admin.post('api/v1/access/users', {
        data: {
            userName: name,
            password,
            kind: 'user',
            isServerAdmin: true,
            disabled: false,
            groupIds: [],
        },
    });
    expect(made.status(), await made.text()).toBe(201);
    const { id } = (await made.json()) as { id: number };

    await page.context().clearCookies();
    const signedIn = await page.request.post('api/v1/session/login', { data: { userName: name, password }, headers });
    expect(signedIn.status(), await signedIn.text()).toBe(200);
    const home = await page.request.put('api/v1/me/home-folder', { data: { path: folder }, headers });
    expect(home.status(), await home.text()).toBe(200);
    const limited = await admin.put(`api/v1/access/quotas/${id}`, { data: { limitMegabytes: 1 } });
    expect(limited.status(), await limited.text()).toBe(200);
    await admin.dispose();
}

/** Opens (`open`) or closes the sidebar on a phone, where it is an overlay; a computer shows it beside the page. */
async function phoneSidebar(page: Page, open: boolean): Promise<void> {
    if (page.viewportSize()!.width > 640) return;
    const toggle = page.locator('.sidebar-toggle');
    if (((await toggle.getAttribute('aria-expanded')) === 'true') !== open) await press(page, toggle);
    await expect(toggle).toHaveAttribute('aria-expanded', String(open));
}

/** Picks `size` bytes to upload into the folder shown, from the location bar (computer) or its "⋯" menu (phone). */
async function upload(page: Page, name: string, size: number): Promise<void> {
    const chooser = page.waitForEvent('filechooser');
    const button = page.locator('button.upload-button');
    if (await button.isVisible()) await press(page, button);
    else {
        await press(page, page.locator('button.location-more'));
        await press(page, page.locator('.item-menu[role="menu"] [data-entry="upload"]'));
    }
    await (await chooser).setFiles({ name, mimeType: 'application/octet-stream', buffer: Buffer.alloc(size) });
}

test.describe('storage limits', () => {
    // The refused upload answers 507: expected here.
    test.use({ allowedErrors: /files\/uploads|status of 507/ });

    test('the storage bar shows the home folder, and an upload that does not fit is refused @desktop', async ({
        page,
        scratch,
    }) => {
        await limitedAccount(page, scratch);
        await openFolder(page, scratch);
        await phoneSidebar(page, true);

        const bar = page.locator('sfe-storage-bar');
        await expect(bar).toHaveAttribute('title', /^Your home folder holds \d+% of its storage limit\./);
        await expect(bar.locator('.storage-line')).toContainText('of 1 MB');
        await phoneSidebar(page, false);

        await upload(page, 'Too big.bin', 2 * 1024 * 1024);
        const refused = page.locator('.upload-file[data-state="failed"]', { hasText: 'Too big.bin' });
        await expect(refused).toBeVisible({ timeout: 20_000 });
        await expect(refused.locator('.upload-state')).toContainText("doesn't fit in the home folder");
        await expect(refused.locator('.upload-state')).toContainText('is left');
    });
});

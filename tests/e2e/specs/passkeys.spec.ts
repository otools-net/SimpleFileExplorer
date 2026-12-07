// Passkeys (agents/docs/features/passkeys.md) on a phone and a desktop: one added on My account, then signing in with
// it without a password, then as the second step after the password. The authenticator is Chromium's virtual one
// (CDP `WebAuthn`), so the projects on WebKit skip. The app runs at localhost, where passkeys work without a public
// address.
import { request, type BrowserContext, type Page } from '@playwright/test';
import { expect, test } from '../fixtures/test';
import { expectFitsScreen } from '../fixtures/layout';
import { press } from '../fixtures/touch';
import { auth, baseURL } from '../paths';

/** An account of `Users` made for this test and device (passkeys and sessions of one device don't touch another's). */
async function makeAccount(name: string, password: string): Promise<void> {
    const admin = await request.newContext({
        baseURL,
        storageState: auth('admin'),
        extraHTTPHeaders: { 'X-SFE-Request': '1' },
    });
    const groups = (await (await admin.get('api/v1/access/groups')).json()) as { id: number; builtIn: string }[];
    const users = groups.find((group) => group.builtIn === 'users')!;
    const response = await admin.post('api/v1/access/users', {
        data: { userName: name, password, kind: 'user', isServerAdmin: false, disabled: false, groupIds: [users.id] },
    });
    expect(response.status(), await response.text()).toBe(201);
    await admin.dispose();
}

/** Chromium's virtual authenticator for `page`: a platform one that verifies its user and keeps passkeys. */
async function addAuthenticator(context: BrowserContext, page: Page): Promise<void> {
    const cdp = await context.newCDPSession(page);
    await cdp.send('WebAuthn.enable');
    await cdp.send('WebAuthn.addVirtualAuthenticator', {
        options: {
            protocol: 'ctap2',
            transport: 'internal',
            hasResidentKey: true,
            hasUserVerification: true,
            isUserVerified: true,
            automaticPresenceSimulation: true,
        },
    });
}

async function signInWithPassword(page: Page, userName: string, password: string): Promise<void> {
    await page.locator('#login-name').fill(userName);
    await page.locator('#login-password').fill(password);
    await press(page, page.getByRole('button', { name: 'Sign in', exact: true }));
}

test.describe('passkeys', () => {
    test.use({ storageState: { cookies: [], origins: [] }, allowedErrors: /status of 401/ });

    test('a passkey added on My account signs in alone, then as the second step @desktop', async ({
        page,
        context,
        browserName,
    }, testInfo) => {
        test.skip(browserName !== 'chromium', 'WebKit has no virtual authenticator (CDP WebAuthn is Chromium only)');
        const userName = `key-${testInfo.project.name}-${Date.now() % 1_000_000}`;
        const password = 'key-pass-1';
        await makeAccount(userName, password);
        await addAuthenticator(context, page);

        await page.goto('./login');
        await signInWithPassword(page, userName, password);
        await expect(page.locator('sfe-listing [data-path]').first()).toBeVisible();
        await page.goto('./admin?section=account&page=passkeys');
        await page.locator('#passkey-name').fill('Phone');
        await page.locator('#passkey-password').fill(password);
        await press(page, page.getByRole('button', { name: 'Add a passkey' }));
        await expect(page.locator('[data-passkey]')).toContainText('Phone');
        await expectFitsScreen(page);

        // Without a password: the passkey alone.
        await context.clearCookies();
        await page.goto('./login');
        await press(page, page.locator('[data-passkey-sign-in]'));
        await expect(page.locator('sfe-listing [data-path]').first()).toBeVisible();

        // After the password: the passkey as the second step, and no code asked.
        await context.clearCookies();
        await page.goto('./login');
        await signInWithPassword(page, userName, password);
        await expect(page.locator('#login-code')).toHaveCount(0);
        await press(page, page.locator('[data-passkey-second-step]'));
        await expect(page.locator('sfe-listing [data-path]').first()).toBeVisible();
    });
});

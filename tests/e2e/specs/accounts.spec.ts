// Accounts and the connection on a phone: sign out from the main menu, a session
// that ended (back to the sign-in page, then where it was), the server not answering (the ⋮ warning), saving a
// preference. Each signs in on its own: signing out ends the session the other specs share.
import { request, type Page } from '@playwright/test';
import { expect, openFolder, test } from '../fixtures/test';
import { expectFitsScreen, expectTapTargets } from '../fixtures/layout';
import fs from 'node:fs';
import path from 'node:path';
import { accounts, auth, baseURL, mailFolder } from '../paths';
import { totp } from '../fixtures/totp';
import { tapSteady } from '../fixtures/touch';

/** Signs `sam` (or `account`) in through the page, by finger. */
async function signIn(page: Page, account: { userName: string; password: string } = accounts.sam): Promise<void> {
    const name = page.getByLabel(/user name|name/i).first();
    await expect(name).toBeVisible();
    await tapSteady(name);
    await name.fill(account.userName);
    await page
        .getByLabel(/password/i)
        .first()
        .fill(account.password);
    await tapSteady(page.getByRole('button', { name: /sign in/i }).first());
}

/**
 * Makes an account for this test and device, as an administrator does: with a confirmed address, and in `Users` (so
 * that it sees the library) when `inUsers` or `askPasswordChange`, which asks it for its own password at the next
 * sign-in.
 */
async function makeAccount(
    name: string,
    password: string,
    { askPasswordChange = false, inUsers = askPasswordChange }: { askPasswordChange?: boolean; inUsers?: boolean } = {},
): Promise<void> {
    const admin = await request.newContext({
        baseURL,
        storageState: auth('admin'),
        extraHTTPHeaders: { 'X-SFE-Request': '1' },
    });
    const groups = (await (await admin.get('api/v1/access/groups')).json()) as { id: number; builtIn: string }[];
    const users = groups.find((group) => group.builtIn === 'users')!;
    const response = await admin.post('api/v1/access/users', {
        data: {
            userName: name,
            password,
            kind: 'user',
            isServerAdmin: false,
            disabled: false,
            email: `${name}@example.com`,
            groupIds: inUsers ? [users.id] : [],
            askPasswordChange,
        },
    });
    expect(response.status(), await response.text()).toBe(201);
    await admin.dispose();
}

/** Turns the second step of `account` on, as on My account (the code an app would show); returns its secret. */
async function turnSecondStepOn(account: { userName: string; password: string }): Promise<string> {
    const session = await request.newContext({ baseURL, extraHTTPHeaders: { 'X-SFE-Request': '1' } });
    const signedIn = await session.post('api/v1/session/login', { data: account });
    expect(signedIn.status(), await signedIn.text()).toBe(200);
    const setup = (await (await session.post('api/v1/me/second-step', { data: {} })).json()) as { secret: string };
    const confirmed = await session.post('api/v1/me/second-step/confirm', { data: { code: totp(setup.secret) } });
    expect(confirmed.ok(), await confirmed.text()).toBe(true);
    await session.dispose();
    return setup.secret;
}

/** The reset code mailed to `to`, read from the `.eml` files the app writes (scripts/server.mjs). */
async function mailedCode(to: string): Promise<string> {
    let code = '';
    await expect(async () => {
        const files = fs.existsSync(mailFolder) ? fs.readdirSync(mailFolder).filter((f) => f.endsWith('.eml')) : [];
        const texts = files.map((f) => fs.readFileSync(path.join(mailFolder, f), 'utf8'));
        const mail = texts.find((text) => text.includes(`<${to}>`) && text.includes('reset your password'));
        code = /[A-Z2-9]{4}(-[A-Z2-9]{4}){3}/.exec(mail ?? '')?.[0] ?? '';
        expect(code).not.toBe('');
    }).toPass({ timeout: 15_000 });
    return code;
}

test.describe('accounts', () => {
    // Signed out: the app's requests are refused (401) until the sign-in page shows.
    test.use({ storageState: { cookies: [], origins: [] }, allowedErrors: /status of 401/ });

    test('sign out from the main menu', async ({ page }) => {
        await page.goto('./');
        await signIn(page);
        await expect(page.locator('sfe-listing [data-path]').first()).toBeVisible();
        await tapSteady(page.getByRole('button', { name: 'More', exact: true }));
        await tapSteady(page.locator('sfe-main-menu #menu').getByRole('menuitem', { name: 'Sign out' }));
        await expect(page.getByLabel(/password/i).first()).toBeVisible();
        await expectFitsScreen(page);
    });

    test('a session that ended: the sign-in page, then back to the folder', async ({ page, context }) => {
        await page.goto('./');
        await signIn(page);
        await expect(page.locator('sfe-listing [data-path]').first()).toBeVisible();
        // Ended on the server's side (expired, signed out elsewhere): the browser's cookie is no longer good.
        await context.clearCookies();
        await page.goto('./?path=' + encodeURIComponent('Photos/2025 Mountains'));
        await signIn(page);
        await expect.poll(() => new URL(page.url()).searchParams.get('path')).toBe('Photos/2025 Mountains');
        await expect(page.locator('sfe-listing [data-path]').first()).toBeVisible();
    });

    test('a second step: the code after the password, typed by finger', async ({ page }, testInfo) => {
        // Its own account per device and run: a code works only for a time step after the last one used, so devices
        // sharing one account waited 30 s for each other (four of them ran past the test's minute).
        const userName = `step-${testInfo.project.name}-${Date.now() % 1_000_000}`;
        const account = { userName, password: 'step-pass-1' };
        await makeAccount(account.userName, account.password, { inUsers: true });
        const secret = await turnSecondStepOn(account);
        await page.goto('./');
        await signIn(page, account);
        const code = page.getByLabel('Code', { exact: true });
        await expect(code).toBeVisible();
        await expectFitsScreen(page);
        await expectTapTargets(page, '.account-form');
        await tapSteady(code);
        // The next time step's code: the step that turned the second step on has been used (the server takes one
        // step either side of its own).
        await code.fill(totp(secret, Date.now(), 1));
        await tapSteady(page.getByRole('button', { name: 'Sign in', exact: true }));
        await expect(page.locator('sfe-listing [data-path]').first()).toBeVisible();
    });

    test('a forgotten password reset with the code mailed, by finger', async ({ page }, testInfo) => {
        // Its own account per device and run: the projects run at once, and a reset signs the account out everywhere.
        const name = `reset-${testInfo.project.name}-${Date.now() % 1_000_000}`;
        await makeAccount(name, 'old-password-1');
        await page.goto('./login');
        await tapSteady(page.getByRole('link', { name: 'Reset the password' }));
        const field = page.locator('#reset-name');
        await tapSteady(field);
        await field.fill(name);
        await tapSteady(page.getByRole('button', { name: 'Send a code by e-mail' }));
        await expect(page.locator('#reset-code')).toBeVisible();
        await expectFitsScreen(page);
        await expectTapTargets(page, '.account-form');

        const code = await mailedCode(`${name}@example.com`);
        await page.locator('#reset-code').fill(code);
        await page.locator('#reset-password').fill('new-password-2');
        await page.locator('#reset-confirm').fill('new-password-2');
        await tapSteady(page.getByRole('button', { name: 'Set the password and sign in' }));
        // A new account is in no space: signed in, the page says so (the reset and the sign-in worked).
        await expect(page.getByRole('alert')).toContainText("isn't in any space");
    });

    test('a password set by an administrator: changed on its page before anything else, by finger', async ({
        page,
    }, testInfo) => {
        const name = `asked-${testInfo.project.name}-${Date.now() % 1_000_000}`;
        await makeAccount(name, 'given-by-admin-1', { askPasswordChange: true });
        await page.goto('./');
        await signIn(page, { userName: name, password: 'given-by-admin-1' });
        await expect(page.getByRole('heading', { name: 'Choose a new password' })).toBeVisible();
        await expectFitsScreen(page);
        await expectTapTargets(page, '.account-form');

        await page.locator('#change-current').fill('given-by-admin-1');
        await page.locator('#change-password').fill('my-own-password-2');
        await page.locator('#change-confirm').fill('my-own-password-2');
        await tapSteady(page.getByRole('button', { name: 'Change the password' }));
        await expect(page.locator('sfe-listing [data-path]').first()).toBeVisible();
    });

    test('sign out everywhere: the other browser signs in again, this one stays', async ({
        page,
        browser,
    }, testInfo) => {
        // Its own account per device and run: one shared by the devices running at once ended the others' sessions.
        const userName = `everywhere-${testInfo.project.name}-${Date.now() % 1_000_000}`;
        const account = { userName, password: 'everywhere-pass-1' };
        await makeAccount(account.userName, account.password, { inUsers: true });
        const elsewhere = await browser.newContext({ baseURL: test.info().project.use.baseURL });
        const other = await elsewhere.newPage();
        await other.goto('./');
        await signIn(other, account);
        await expect(other.locator('sfe-listing [data-path]').first()).toBeVisible();

        await page.goto('./');
        await signIn(page, account);
        await expect(page.locator('sfe-listing [data-path]').first()).toBeVisible();
        await page.goto('./admin?section=account&page=password');
        page.once('dialog', (dialog) => void dialog.accept());
        await tapSteady(page.getByRole('button', { name: 'Sign out everywhere' }));
        await expect(page.locator('.toast').filter({ hasText: 'other browsers' })).toBeVisible();
        await expectTapTargets(page, 'sfe-sign-out-everywhere');

        await other.reload();
        await expect(other.getByLabel(/password/i).first()).toBeVisible();
        await page.reload();
        await expect(page.getByRole('button', { name: 'Sign out everywhere' })).toBeVisible();
        await elsewhere.close();
    });
});

test.describe('the connection', () => {
    // The change feed refused while "the server is down": the browser logs it.
    test.use({ allowedErrors: /api\/v1\/files\/changes|ERR_FAILED|EventSource/ });

    test('the server not answering: a warning on the ⋮, gone when it answers again', async ({ page }) => {
        await page.clock.install();
        await page.route('**/api/v1/files/changes?*', (route) => route.abort());
        await openFolder(page, 'Photos');
        const more = page.getByRole('button', { name: /^More/ }).first();
        await page.clock.fastForward(11_000);
        await expect(more.locator('.menu-keep-alive.failing')).toBeVisible();
        await tapSteady(more);
        await expect(page.locator('sfe-main-menu .menu-server-lost')).toBeVisible();
        await expectFitsScreen(page);
        await expectTapTargets(page, 'sfe-main-menu');
        await page.keyboard.press('Escape');

        await page.unroute('**/api/v1/files/changes?*');
        await page.clock.fastForward(70_000);
        await expect(more.locator('.menu-keep-alive.failing')).toHaveCount(0, { timeout: 15_000 });
    });
});

test.describe('preferences', () => {
    test.use({ account: 'sam' });

    test('a preference saved from a phone, kept after a reload', async ({ page }, testInfo) => {
        // One device: the projects run at once, and this is one account's setting.
        test.skip(testInfo.project.name !== 'android-small', "one account's setting: on the narrowest phone only");
        // My account: the preferences of the account signed in (the other sections are the administrators').
        let id = '';
        const open = async () => {
            // The boxes show the defaults until the account's own values come.
            const loaded = page.waitForResponse(
                (response) => response.url().includes('api/v1/me/preferences') && response.request().method() === 'GET',
            );
            await page.goto('./admin?section=account');
            await loaded;
            await expect(page.locator('.admin-head')).toBeVisible();
            const all = page.getByRole('button', { name: 'Show all settings' });
            if (await all.isVisible()) await tapSteady(all);
            const box = id
                ? page.locator(`input#${id}`)
                : page.locator('main .setting-check input[type=checkbox]:enabled').first();
            await expect(box).toBeVisible();
            id ||= (await box.getAttribute('id'))!;
            return box;
        };
        const button = page.locator('main').getByRole('button', { name: 'Save', exact: true });
        // Saved once the server answered (the button is disabled while saving too; leaving earlier cancels it).
        const save = async () => {
            const saved = page.waitForResponse(
                (response) =>
                    response.url().includes('api/v1/me/preferences') && response.request().method() === 'PATCH',
            );
            await tapSteady(button);
            expect((await saved).ok()).toBe(true);
            await expect(button).toBeDisabled();
        };
        let box = await open();
        await expectFitsScreen(page);
        const before = await box.isChecked();
        await tapSteady(box);
        await expect(button).toBeEnabled();
        await save();

        box = await open();
        await expect(box).toBeChecked({ checked: !before });
        // Back as it was: the account is shared with other specs.
        await tapSteady(box);
        await save();
    });
});

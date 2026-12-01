// Once per run, on the fresh app started by scripts/server.mjs: the administrator (setup), a limited account, a
// scan of the library, then each account's signed-in browser state (cookies) for the specs (`storageState`).
import { request, type APIRequestContext } from '@playwright/test';
import fs from 'node:fs';
import path from 'node:path';
import { accounts, auth, baseURL, secondStepSecret, setupCode } from '../paths';
import { totp } from '../fixtures/totp';

const headers = { 'X-SFE-Request': '1' };

async function call<T = unknown>(api: APIRequestContext, method: string, url: string, data?: unknown): Promise<T> {
    const response = await api.fetch(url, { method, data });
    const text = await response.text();
    if (!response.ok()) throw new Error(`${method} ${url}: ${response.status()} ${text}`);
    return (text ? JSON.parse(text) : null) as T;
}

/**
 * Saves `api`'s sign-in for the specs, with the panel of the setup's scan dismissed in its browser storage, as a user
 * who has seen it once: else it shows on every page of every test (each starts with a fresh browser), above the
 * listing. The panel itself gets specs of its own.
 */
async function saveSignIn(api: APIRequestContext, file: string, scanStartedAt: string): Promise<void> {
    const state = await api.storageState();
    const origin = new URL(baseURL).origin;
    state.origins = [{ origin, localStorage: [{ name: 'sfe.scan.dismissed', value: scanStartedAt }] }];
    fs.writeFileSync(file, JSON.stringify(state, null, 2));
}

export default async function globalSetup(): Promise<void> {
    fs.mkdirSync(path.dirname(auth('admin')), { recursive: true });

    const admin = await request.newContext({ baseURL, extraHTTPHeaders: headers });
    await call(admin, 'POST', 'api/v1/setup', {
        code: setupCode,
        userName: accounts.admin.userName,
        password: accounts.admin.password,
        displayName: 'Alex (admin)',
        libraryName: 'Home media',
    });
    await call(admin, 'POST', 'api/v1/scan', { path: '' });
    let scanStartedAt = '';
    for (let i = 0; ; i++) {
        const scan = await call<{ state?: string; startedAt?: string }>(admin, 'GET', 'api/v1/scan');
        // Idle: not started yet; then running; then completed (or failed, cancelled).
        if (scan.state !== 'running' && scan.state !== 'idle') {
            scanStartedAt = scan.startedAt ?? '';
            break;
        }
        if (i > 200) throw new Error('the scan of the sample library did not end in a minute');
        await new Promise((resolve) => setTimeout(resolve, 300));
    }

    const groups = await call<{ groups?: { id: number; name: string }[] } | { id: number; name: string }[]>(
        admin,
        'GET',
        'api/v1/access/groups',
    );
    const users = (Array.isArray(groups) ? groups : (groups.groups ?? [])).find((group) => /users/i.test(group.name));
    if (!users) throw new Error('no Users group');
    await call(admin, 'POST', 'api/v1/access/users', {
        userName: accounts.sam.userName,
        displayName: 'Sam',
        password: accounts.sam.password,
        kind: 'user',
        isServerAdmin: false,
        disabled: false,
        groupIds: [users.id],
    });
    await call(admin, 'POST', 'api/v1/access/users', {
        userName: accounts.pat.userName,
        displayName: 'Pat',
        password: accounts.pat.password,
        kind: 'user',
        isServerAdmin: false,
        disabled: false,
        groupIds: [users.id],
    });
    await call(admin, 'POST', 'api/v1/access/users', {
        userName: accounts.tess.userName,
        displayName: 'Tess',
        password: accounts.tess.password,
        kind: 'user',
        isServerAdmin: false,
        disabled: false,
        groupIds: [users.id],
    });
    // The specs opening `./` expect the listing: the library's start page is its top (dashboard.spec opens its own).
    await call(admin, 'PATCH', 'api/v1/settings?level=tenant', { values: { 'browse.startPage': 'root' } });
    await saveSignIn(admin, auth('admin'), scanStartedAt);
    await admin.dispose();

    const sam = await request.newContext({ baseURL, extraHTTPHeaders: headers });
    await call(sam, 'POST', 'api/v1/session/login', {
        userName: accounts.sam.userName,
        password: accounts.sam.password,
        remember: true,
    });
    await saveSignIn(sam, auth('sam'), scanStartedAt);

    // Tess turns her second step on, as on My account (the code an app would show).
    const tess = await request.newContext({ baseURL, extraHTTPHeaders: headers });
    await call(tess, 'POST', 'api/v1/session/login', {
        userName: accounts.tess.userName,
        password: accounts.tess.password,
    });
    const setup = await call<{ secret: string }>(tess, 'POST', 'api/v1/me/second-step', {});
    await call(tess, 'POST', 'api/v1/me/second-step/confirm', { code: totp(setup.secret) });
    fs.writeFileSync(secondStepSecret, setup.secret);
    await tess.dispose();
    await sam.dispose();
}

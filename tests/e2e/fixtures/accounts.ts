// Accounts a spec makes for itself. The specs share `admin`, and what an account starts is told to every page of
// that account: the end of a background task (a scan, a search for similar pictures) shows a toast in each. A spec
// starting many tasks signs in as its own administrator, so its toasts stay on its own page.
import { request, type Page } from '@playwright/test';
import { expect } from './test';
import { auth, baseURL } from '../paths';

const headers = { 'X-SFE-Request': '1' };

/**
 * Makes `name` a server administrator of its own (every right) and signs `page` in as it, instead of `admin`.
 * Returns its id. The name must be new per device and run (the projects run at once).
 */
export async function signInAsOwnAdministrator(page: Page, name: string): Promise<number> {
    const password = `${name}-password-1`;
    const admin = await request.newContext({ baseURL, storageState: auth('admin'), extraHTTPHeaders: headers });
    const made = await admin.post('api/v1/access/users', {
        data: { userName: name, password, kind: 'user', isServerAdmin: true, disabled: false, groupIds: [] },
    });
    expect(made.status(), await made.text()).toBe(201);
    const { id } = (await made.json()) as { id: number };
    await admin.dispose();

    await page.context().clearCookies();
    const signedIn = await page.request.post('api/v1/session/login', { data: { userName: name, password }, headers });
    expect(signedIn.status(), await signedIn.text()).toBe(200);
    return id;
}

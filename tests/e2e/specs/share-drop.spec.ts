// A link that receives files ("file drop", agents/docs/features/file-drop.md): a guest opens it signed out, sees
// nothing of the folder, sends files by choosing them, on every phone and the desktop; a name already there is kept
// as both. The link is made through the owner's API on the test's own scratch folder.
import fs from 'node:fs';
import path from 'node:path';
import { request, type APIRequestContext } from '@playwright/test';
import { auth, baseURL, library } from '../paths';
import { expect, test } from '../fixtures/test';

const headers = { 'X-SFE-Request': '1' };

let admin: APIRequestContext;

test.beforeAll(async () => {
    admin = await request.newContext({ baseURL, storageState: auth('admin'), extraHTTPHeaders: headers });
    const on = await admin.patch('api/v1/settings?level=tenant', { data: { values: { 'shares.enabled': true } } });
    expect(on.ok(), await on.text()).toBe(true);
});

test.afterAll(async () => {
    await admin.dispose();
});

let addresses = 0;

test('@smoke a guest sends files through a link that receives them, and sees nothing of the folder', async ({
    page,
    scratch,
}) => {
    const made = await admin.post('api/v1/me/shares', {
        data: { path: scratch, uploadOnly: true, label: 'Send us your photos', dropFileLimit: 1024 * 1024 },
    });
    expect(made.status(), await made.text()).toBe(201);
    const share = (await made.json()) as { link: string };

    await page.context().clearCookies();
    await page.setExtraHTTPHeaders({ 'X-Forwarded-For': `10.${90 + test.info().parallelIndex}.${++addresses}.1` });
    const requests: string[] = [];
    page.on('request', (sent) => requests.push(sent.url()));
    await page.goto(share.link);

    await expect(page.getByRole('heading', { name: 'Send us your photos', level: 1 })).toBeVisible();
    await expect(page.locator('[data-share-drop-max]')).toHaveText('Each file can be up to 1 MB.');
    await expect(page.locator('[data-share-path]')).toHaveCount(0);
    await expect(page.getByText('A.jpg')).toHaveCount(0);

    await page.locator('[data-share-drop-input]').setInputFiles([
        { name: 'From a guest.txt', mimeType: 'text/plain', buffer: Buffer.from('hello') },
        { name: 'A.jpg', mimeType: 'image/jpeg', buffer: Buffer.from('not the photo that is there') },
        { name: 'Too large.bin', mimeType: 'application/octet-stream', buffer: Buffer.alloc(1024 * 1024 + 1) },
    ]);

    await expect(page.locator('[data-share-drop-sent]')).toHaveText('2 files sent.');
    await expect(page.locator('[data-share-drop-item][data-state="failed"]')).toContainText('Too large.bin');
    const folder = path.join(library, scratch);
    expect(fs.readFileSync(path.join(folder, 'From a guest.txt'), 'utf8')).toBe('hello');
    expect(fs.statSync(path.join(folder, 'A.jpg')).size).toBeGreaterThan(1000);
    expect(fs.readdirSync(folder).filter((name) => name.startsWith('A')).length).toBe(2);
    expect(fs.existsSync(path.join(folder, 'Too large.bin'))).toBe(false);

    const app = requests.filter((url) => url.startsWith(baseURL)).map((url) => url.slice(baseURL.length));
    expect(
        requests.filter((url) => !url.startsWith(baseURL)),
        'requests to other sites',
    ).toEqual([]);
    expect(
        app.filter((url) => url.startsWith('api/') && !url.startsWith('api/v1/shared/')),
        'app routes the page called',
    ).toEqual([]);
});

// 3D models (model-viewer.md): glTF (one file, or with its files beside it), STL and OBJ drawn in the viewer, a glTF
// naming a file outside its folder refused. On phones and a desktop, each in a scratch folder of its own.
import type { Page } from '@playwright/test';
import fs from 'node:fs';
import path from 'node:path';
import { expect, item, openFolder, quietScans, quietToasts, test } from '../fixtures/test';
import { library, repo } from '../paths';
import { swipe, tapWhenSettled } from '../fixtures/touch';

const samples = path.join(repo, 'tests/samples/formats');
const models = ['cube.glb', 'crate.gltf', 'crate.bin', 'crate.png', 'pyramid.stl', 'pyramid.obj'];

/** Copies the model samples into the scratch folder (and a glTF reaching outside it), and lists it. */
async function openModels(page: Page, scratch: string): Promise<void> {
    await quietScans(page);
    await quietToasts(page);
    for (const name of models) fs.copyFileSync(path.join(samples, name), path.join(library, scratch, name));
    const outside = { asset: { version: '2.0' }, buffers: [{ uri: '../secret.bin', byteLength: 4 }] };
    fs.writeFileSync(path.join(library, scratch, 'outside.gltf'), JSON.stringify(outside));
    await openFolder(page, scratch);
}

async function open(page: Page, scratch: string, name: string, touch: boolean): Promise<void> {
    await expect(page.locator('dialog.viewer')).toBeAttached();
    const link = item(page, `${scratch}/${name}`).locator('.item-link').first();
    if (touch) await tapWhenSettled(page, link);
    else await link.click(); // mouse: the desktop project has no touch screen
    await expect(page.locator('dialog.viewer[open] .viewer-title strong')).toHaveText(name);
}

test.describe('@desktop 3D models', () => {
    test('a model of each kind is drawn in the viewer, and its view resets', async ({
        page,
        scratch,
        hasTouch,
        browserName,
    }) => {
        await openModels(page, scratch);
        const view = page.locator('dialog.viewer[open] sfe-model-view');
        for (const [name, details] of [
            ['cube.glb', 'glTF (GLB) · 12 triangles'],
            ['crate.gltf', 'glTF · 12 triangles'],
            ['pyramid.stl', 'STL · 6 triangles'],
            ['pyramid.obj', 'OBJ · 6 triangles'],
        ]) {
            await open(page, scratch, name, hasTouch);
            await expect(view.locator('.text-status'), name).toContainText(details, { timeout: 20_000 });
            await expect(view.locator('canvas')).toBeVisible();
            await expect(view.locator('[data-reset]')).toBeEnabled();
            await page.keyboard.press('Escape');
            await expect(page.locator('dialog.viewer[open]')).toHaveCount(0);
        }

        // Turned with the mouse or a finger (none on WebKit: no swipe in Playwright), then back to the start; the
        // viewer stays on the model (a finger's move turns it, not to the next file).
        await open(page, scratch, 'cube.glb', hasTouch);
        await expect(view.locator('.text-status')).toBeVisible({ timeout: 20_000 });
        const box = (await view.locator('canvas').boundingBox())!;
        const centre = { x: box.x + box.width / 2, y: box.y + box.height / 2 };
        if (!hasTouch) {
            await page.mouse.move(centre.x, centre.y); // mouse: the desktop's way to turn it
            await page.mouse.down(); // mouse: the desktop's way to turn it
            await page.mouse.move(centre.x + 80, centre.y + 20, { steps: 5 }); // mouse: the desktop's way to turn it
            await page.mouse.up(); // mouse: the desktop's way to turn it
            await view.locator('[data-reset]').click(); // mouse: the desktop project has no touch screen
        } else {
            if (browserName === 'chromium') await swipe(page, centre, { x: centre.x + 80, y: centre.y + 20 });
            await tapWhenSettled(page, view.locator('[data-reset]'));
        }
        await expect(page.locator('dialog.viewer[open] .viewer-title strong')).toHaveText('cube.glb');
    });

    test('a glTF model naming a file outside its folder is not drawn', async ({ page, scratch, hasTouch }) => {
        await openModels(page, scratch);
        await open(page, scratch, 'outside.gltf', hasTouch);

        const view = page.locator('dialog.viewer[open] sfe-model-view');
        await expect(view).toContainText('This model needs the file “../secret.bin”', { timeout: 20_000 });
        await expect(view.locator('canvas')).toBeHidden();
    });
});

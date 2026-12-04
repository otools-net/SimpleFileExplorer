// The picture editor on a phone: Edit picture… from a picture's menu opens it. The editor first checks that the browser
// lets the page read back what it draws on a canvas (core/canvas-probe.ts): a real browser must pass that check, which
// unit tests (jsdom, fake canvases) can't show. Firefox's refusal (resistFingerprinting) is checked by hand
// (agents/docs/features/picture-editor.md).
import { expect, item, openFolder, test } from '../fixtures/test';
import { tapWhenSettled } from '../fixtures/touch';

test.describe('picture editor', () => {
    test('Edit picture… opens the editor on the picture, the canvas check passing', async ({ page, scratch }) => {
        await openFolder(page, scratch);
        await tapWhenSettled(page, item(page, `${scratch}/A.jpg`).locator('.item-menu-button'));
        await page.locator('.item-menu[role="menu"] [data-entry="editPicture"]').tap();

        const editor = page.locator('dialog.image-editor[open]');
        await expect(editor).toBeVisible();
        await expect(editor.locator('.editor-canvas canvas')).toBeAttached();
        await expect(page.locator('.toast.error')).toHaveCount(0);
    });

    test('a picture turned a quarter right is saved as a copy, its sides swapped', async ({ page, scratch }) => {
        await openFolder(page, scratch);
        await tapWhenSettled(page, item(page, `${scratch}/A.jpg`).locator('.item-menu-button'));
        await page.locator('.item-menu[role="menu"] [data-entry="editPicture"]').tap();
        const editor = page.locator('dialog.image-editor[open]');
        await expect(editor.locator('.editor-canvas canvas')).toBeAttached();

        await editor.locator('[data-tool="rotate"]').tap();
        await editor.locator('[data-turn="rotate-right"]').tap();
        await expect(editor.locator('.viewer-title span')).toHaveText(/2400 × 1600 → 1600 × 2400|^$/);
        await editor.locator('[data-save="copy"]').tap();
        // Two places (the folder for edited pictures, next to the original): the first is the editor's folder.
        await page.locator('.item-menu[role="menu"] [data-entry="copy-output"]').tap();

        await expect(page.locator('.toast').last()).toContainText('1600 × 2400');
    });

    test('an arrow drawn by a drag is on the picture, in its colour, and saved with it', async ({ page, scratch }) => {
        await openFolder(page, scratch);
        await tapWhenSettled(page, item(page, `${scratch}/A.jpg`).locator('.item-menu-button'));
        await page.locator('.item-menu[role="menu"] [data-entry="editPicture"]').tap();
        const editor = page.locator('dialog.image-editor[open]');
        await expect(editor.locator('.editor-canvas canvas')).toBeAttached();
        await editor.locator('[data-tool="arrow"]').tap();
        await editor.locator('.draw-swatch[aria-label="Red"]').tap();

        const box = (await editor.locator('.draw-layer').boundingBox())!;
        await page.mouse.move(box.x + box.width * 0.2, box.y + box.height * 0.5);
        await page.mouse.down();
        await page.mouse.move(box.x + box.width * 0.5, box.y + box.height * 0.5, { steps: 5 });
        await page.mouse.move(box.x + box.width * 0.8, box.y + box.height * 0.5, { steps: 5 });
        await page.mouse.up();

        await expect(editor.locator('button[aria-label="Undo"]')).toHaveAttribute('title', /Arrow/);
        // The middle of the shaft, on the picture itself (not the preview): red.
        const pixel = await editor.locator('.editor-canvas canvas').evaluate((canvas: HTMLCanvasElement) => {
            const data = canvas.getContext('2d')!.getImageData(canvas.width / 2, canvas.height / 2, 1, 1).data;
            return [...data.slice(0, 3)];
        });
        expect(pixel[0]).toBeGreaterThan(180);
        expect(pixel[1]).toBeLessThan(90);
        await editor.locator('[data-save="copy"]').tap();
        // Two places (the folder for edited pictures, next to the original): the first is the editor's folder.
        await page.locator('.item-menu[role="menu"] [data-entry="copy-output"]').tap();
        await expect(page.locator('.toast').last()).toContainText('2400 × 1600');
    });

    test('a text typed where the picture is tapped is written on it', async ({ page, scratch }) => {
        await openFolder(page, scratch);
        await tapWhenSettled(page, item(page, `${scratch}/A.jpg`).locator('.item-menu-button'));
        await page.locator('.item-menu[role="menu"] [data-entry="editPicture"]').tap();
        const editor = page.locator('dialog.image-editor[open]');
        await expect(editor.locator('.editor-canvas canvas')).toBeAttached();
        await editor.locator('[data-tool="text"]').tap();

        const layer = (await editor.locator('.text-layer').boundingBox())!;
        await page.touchscreen.tap(layer.x + layer.width * 0.3, layer.y + layer.height * 0.4);
        const box = editor.locator('.text-draft');
        await expect(box).toBeFocused();
        await page.keyboard.type('Summit');
        await page.keyboard.press('Control+Enter');

        await expect(box).toHaveCount(0);
        await expect(editor.locator('button[aria-label="Undo"]')).toHaveAttribute('title', /Text “Summit”/);
        await expect(editor).toBeVisible();
    });

    test('a box drawn is selected, moved and deleted with the select tool', async ({ page, scratch }) => {
        await openFolder(page, scratch);
        await tapWhenSettled(page, item(page, `${scratch}/A.jpg`).locator('.item-menu-button'));
        await page.locator('.item-menu[role="menu"] [data-entry="editPicture"]').tap();
        const editor = page.locator('dialog.image-editor[open]');
        await expect(editor.locator('.editor-canvas canvas')).toBeAttached();
        const undo = editor.locator('button[aria-label="Undo"]');
        const dragOn = async (selector: string, from: [number, number], to: [number, number]) => {
            const box = (await editor.locator(selector).boundingBox())!;
            const at = ([x, y]: [number, number]) => [box.x + box.width * x, box.y + box.height * y] as const;
            await page.mouse.move(...at(from));
            await page.mouse.down();
            await page.mouse.move(...at([(from[0] + to[0]) / 2, (from[1] + to[1]) / 2]), { steps: 4 });
            await page.mouse.move(...at(to), { steps: 4 });
            await page.mouse.up();
        };

        await editor.locator('[data-tool="rect"]').tap();
        await dragOn('.draw-layer', [0.3, 0.3], [0.6, 0.6]);
        await expect(undo).toHaveAttribute('title', /Rectangle/);

        await editor.locator('[data-tool="select"]').tap();
        // Picked on its outline (an empty box is picked by its lines): its dashed box shows around it.
        await dragOn('.select-layer', [0.45, 0.3], [0.45, 0.3]);
        const picture = (await editor.locator('.select-layer').boundingBox())!;
        const before = (await editor.locator('.selection-box').boundingBox())!;
        expect(before.height / picture.height).toBeGreaterThan(0.25);
        // Dragged by its outline, a tenth of the picture down: the box follows.
        await dragOn('.select-layer', [0.45, 0.3], [0.55, 0.4]);
        await expect(undo).toHaveAttribute('title', /Rectangle moved/);
        const after = (await editor.locator('.selection-box').boundingBox())!;
        expect((after.y - before.y) / picture.height).toBeCloseTo(0.1, 1);
        expect((after.x - before.x) / picture.width).toBeCloseTo(0.1, 1);

        await editor.getByRole('button', { name: 'Delete' }).tap();
        await expect(undo).toHaveAttribute('title', /Rectangle deleted/);
        await expect(editor.locator('.selection-box')).toHaveCount(0);
    });
});

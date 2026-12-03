// Administration › Background tasks › Sync jobs on a phone (agents/docs/features/sync-jobs.md#the-page): a job made
// with the editor's two folder pickers, its dry run and list, a run, a schedule and the next run shown, a mirror's
// deletes held then let past with Run and delete. Each test works in its scratch folder; its job's name carries the
// folder's, as other workers' jobs share the page.
import fs from 'node:fs';
import path from 'node:path';
import type { Page } from '@playwright/test';
import { expect, test } from '../fixtures/test';
import { library } from '../paths';

const page_ = './admin?section=tasks&page=sync';
const headers = { 'X-SFE-Request': '1' };

/** The source `<scratch>/Inside` holding A.jpg, the target `<scratch>/Target` empty. */
function seed(scratch: string): void {
    const folder = path.join(library, scratch);
    fs.copyFileSync(path.join(folder, 'A.jpg'), path.join(folder, 'Inside', 'A.jpg'));
    fs.mkdirSync(path.join(folder, 'Target'));
}

/** Opens the side's picker (a new job's source is open already), then a folder in it after the other. */
async function pick(page: Page, side: 'source' | 'target', names: string[]): Promise<void> {
    const field = page.locator(`[data-side="${side}"]`);
    const toggle = field.locator('.sync-chosen button');
    if ((await toggle.getAttribute('aria-expanded')) !== 'true') await toggle.tap();
    for (const name of names) {
        await field.locator('.transfer-folder', { hasText: name }).first().tap();
        await expect(field.locator('.transfer-crumbs strong')).toHaveText(name);
    }
    await toggle.tap();
    await expect(toggle).toHaveAttribute('aria-expanded', 'false');
    await expect(field.locator('.sync-chosen-place')).toContainText(names.at(-1)!);
}

test.describe('sync jobs', () => {
    test.beforeEach(({ page }) => page.on('dialog', (dialog) => dialog.accept()));

    test('a job made with the two pickers: dry run and its list, run, schedule, delete', async ({ page, scratch }) => {
        seed(scratch);
        const name = `Copy ${path.basename(scratch)}`;
        const [scratchRoot, leaf] = scratch.split('/');
        await page.goto(page_);
        await page.getByRole('button', { name: 'New sync job' }).tap();
        await page.locator('#sync-name').fill(name);
        await pick(page, 'source', [scratchRoot, leaf, 'Inside']);
        await pick(page, 'target', [scratchRoot, leaf, 'Target']);
        await page.getByRole('button', { name: 'Save', exact: true }).tap();
        const row = page.locator('.sync-row', { hasText: name });
        await expect(row).toContainText('Never run');

        await test.step('a dry run: its list opens when it ends, nothing written', async () => {
            await row.getByRole('button', { name: 'Dry run', exact: true }).tap();
            const sheet = page.locator('.sync-dry-list');
            await expect(sheet.locator('[data-action="copy"]', { hasText: 'A.jpg' })).toBeVisible({ timeout: 15_000 });
            expect(fs.existsSync(path.join(library, scratch, 'Target', 'A.jpg'))).toBe(false);
            await page.locator('button[sheetFooter]', { hasText: 'Close' }).tap();
            await row.getByRole('button', { name: 'Last dry run' }).tap();
            await expect(sheet.locator('[data-action="copy"]', { hasText: 'A.jpg' })).toBeVisible();
            await page.locator('button[sheetFooter]', { hasText: 'Close' }).tap();
        });

        await test.step('a run copies the file, its summary shows on the job', async () => {
            await row.getByRole('button', { name: 'Run', exact: true }).tap();
            await expect(row.locator('.sync-summary')).toBeVisible({ timeout: 15_000 });
            await expect(row).toContainText('Last run');
            expect(fs.existsSync(path.join(library, scratch, 'Target', 'A.jpg'))).toBe(true);
        });

        await test.step('a schedule: the next run shows on the job', async () => {
            await row.getByRole('button', { name: 'Schedule' }).tap();
            await row.locator('sfe-schedule-form').getByRole('button', { name: 'Save' }).tap();
            await expect(row.locator('.sync-next')).toContainText('Next run');
        });

        await test.step('deleted after a question, the files copied stay', async () => {
            await row.getByRole('button', { name: 'Delete' }).tap();
            await expect(row).toHaveCount(0);
            expect(fs.existsSync(path.join(library, scratch, 'Target', 'A.jpg'))).toBe(true);
        });
    });

    test('a mirror past its limit deletes nothing, Run and delete does', async ({ page, scratch }) => {
        seed(scratch);
        const extra = path.join(library, scratch, 'Target', 'B.jpg');
        fs.copyFileSync(path.join(library, scratch, 'B.jpg'), extra);
        const name = `Mirror ${path.basename(scratch)}`;
        const place = (folder: string) => ({ connection: null, path: `${scratch}/${folder}` });
        const job = { name, source: place('Inside'), target: place('Target'), mode: 'mirror', deleteLimitCount: 0 };
        const made = await page.request.post('api/v1/sync-jobs', { headers, data: { ...job, exclusions: [] } });
        expect(made.status()).toBe(201);
        const { id } = await made.json();
        try {
            await page.goto(page_);
            const row = page.locator(`[data-job="${id}"]`);
            await row.getByRole('button', { name: 'Run', exact: true }).tap();
            const runAndDelete = row.getByRole('button', { name: 'Run and delete' });
            await expect(runAndDelete).toBeVisible({ timeout: 15_000 });
            expect(fs.existsSync(extra)).toBe(true);
            await runAndDelete.tap();
            await expect(runAndDelete).toHaveCount(0, { timeout: 15_000 });
            await expect.poll(() => fs.existsSync(extra)).toBe(false);
            expect(fs.existsSync(path.join(library, scratch, 'Target', 'A.jpg'))).toBe(true);
        } finally {
            await page.request.delete(`api/v1/sync-jobs/${id}`, { headers });
        }
    });
});

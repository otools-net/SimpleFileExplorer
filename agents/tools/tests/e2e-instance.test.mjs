import assert from 'node:assert/strict';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { test } from 'node:test';
import { instanceOf } from '../../../tests/e2e/scripts/instance.mjs';

function checkout({ worktree }) {
    const root = fs.mkdtempSync(path.join(os.tmpdir(), 'sfe-instance-test-'));
    if (worktree) fs.writeFileSync(path.join(root, '.git'), 'gitdir: elsewhere\n');
    else fs.mkdirSync(path.join(root, '.git'));
    return root;
}

test('the main checkout keeps port 5181 and <tmp>/sfe-e2e', () => {
    const root = checkout({ worktree: false });
    assert.deepEqual(instanceOf(root, 'T'), { port: 5181, work: path.join('T', 'sfe-e2e') });
});

test('a worktree gets its own port and folder, the same on every run', () => {
    const first = checkout({ worktree: true });
    const second = checkout({ worktree: true });
    const a = instanceOf(first, 'T');
    assert.ok(a.port >= 5300 && a.port < 5900, `port ${a.port}`);
    assert.match(a.work, /sfe-e2e-sfe-instance-test-.+-[0-9a-f]{6}$/);
    if (process.platform === 'win32') assert.equal(instanceOf(first.toUpperCase(), 'T').port, a.port);
    assert.deepEqual(instanceOf(first, 'T'), a);
    assert.notEqual(instanceOf(second, 'T').work, a.work);
});

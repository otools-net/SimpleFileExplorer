// The e2e quick set selects what it says: only `@smoke` / `@reported` tests, on android and iphone. Without the
// projects named, `android-slow` came in through the `@reported @timing` tests and ran every device it depends on in full
// (475 tests instead of ~20, 2026-11-30). Run: `node --test agents/tools/tests/`.
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import fs from 'node:fs';
import path from 'node:path';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';
import { quickSet } from './e2e.mjs';

const e2e = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '../../../tests/e2e');
const cli = path.join(e2e, 'node_modules/@playwright/test/cli.js');

test('the e2e:quick script runs the same set as run.mjs quick', () => {
    const scripts = JSON.parse(fs.readFileSync(path.join(e2e, 'package.json'), 'utf8')).scripts;
    const [project1, project2, grep, pattern] = quickSet;
    assert.equal(scripts['e2e:quick'], `playwright test ${project1} ${project2} ${grep} "${pattern}"`);
});

const noPlaywright = !fs.existsSync(cli) && 'Playwright not installed: npm ci in tests/e2e';

test('the quick set lists only tagged tests on the two phones', { skip: noPlaywright }, () => {
    // Arguments straight to Playwright, no shell: the `|` reaches it as typed.
    const listed = spawnSync(process.execPath, [cli, 'test', '--list', ...quickSet], { cwd: e2e, encoding: 'utf8' });
    assert.equal(listed.status, 0, listed.stderr);
    const tests = listed.stdout.split('\n').filter(line => /^\s+\[[\w-]+\] › /.test(line));
    assert.ok(tests.length > 0, listed.stdout);
    for (const line of tests) {
        assert.match(line, /^\s+\[(android|iphone)\] › /, line);
        assert.match(line, /@smoke|@reported/, line);
    }
});

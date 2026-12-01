import assert from 'node:assert/strict';
import { spawn } from 'node:child_process';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { test } from 'node:test';
import { isStale, slotCount, takeSlot, tryTakeSlot } from './slots.mjs';

function scratch() {
    return fs.mkdtempSync(path.join(os.tmpdir(), 'sfe-slots-test-'));
}

test('the slots asked are taken, then none until one is freed', () => {
    const folder = scratch();
    const first = tryTakeSlot({ folder, count: 2, label: 'a' });
    const second = tryTakeSlot({ folder, count: 2, label: 'b' });
    assert.ok(first && second && first !== second);
    assert.equal(tryTakeSlot({ folder, count: 2, label: 'c' }), null);
    fs.rmSync(first);
    assert.equal(tryTakeSlot({ folder, count: 2, label: 'c' }), first);
});

test("a slot whose process is gone, too old or half written is taken over", async () => {
    const folder = scratch();
    const gone = spawn(process.execPath, ['-e', '']);
    await new Promise(resolve => gone.on('close', resolve));
    const file = path.join(folder, 'slot-0.json');

    fs.writeFileSync(file, JSON.stringify({ pid: gone.pid, started: Date.now() }));
    assert.ok(isStale(file), 'process gone');
    fs.writeFileSync(file, JSON.stringify({ pid: process.pid, started: Date.now() - 4 * 3600 * 1000 }));
    assert.ok(isStale(file), 'older than 3 hours');
    fs.writeFileSync(file, '{"pid": 12');
    assert.ok(isStale(file), 'half written');
    fs.writeFileSync(file, JSON.stringify({ pid: process.pid, started: Date.now() }));
    assert.ok(!isStale(file), 'a live run');
    assert.ok(!isStale(path.join(folder, 'slot-9.json')), 'no file: nothing to take over');

    assert.equal(tryTakeSlot({ folder, count: 1 }), null, 'held by this live process');
});

test('a run waits for a slot and goes when it is freed', async () => {
    const folder = scratch();
    const held = tryTakeSlot({ folder, count: 1, label: 'first' });
    let took = false;
    const waiting = takeSlot({ folder, count: 1, label: 'second', every: 20 }).then(free => {
        took = true;
        return free;
    });
    await new Promise(resolve => setTimeout(resolve, 100));
    assert.equal(took, false, 'waits while the slot is held');
    fs.rmSync(held);
    const free = await waiting;
    assert.equal(JSON.parse(fs.readFileSync(path.join(folder, 'slot-0.json'), 'utf8')).label, 'second');
    free();
    assert.ok(!fs.existsSync(path.join(folder, 'slot-0.json')), 'freed');
});

test('SFE_TEST_SLOTS sets the count; 0 is no limit', async () => {
    assert.equal(slotCount({}), 2);
    assert.equal(slotCount({ SFE_TEST_SLOTS: '4' }), 4);
    assert.equal(slotCount({ SFE_TEST_SLOTS: 'many' }), 2);
    const folder = scratch();
    const free = await takeSlot({ folder, count: 0 });
    free();
    assert.deepEqual(fs.readdirSync(folder), [], 'no slot file without a limit');
});

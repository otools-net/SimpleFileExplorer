// Test slots: how many runs of run.mjs go at once on this machine (worktrees, agents), the others waiting their turn.
// A slot is a file created only if absent (`wx`), holding its run's process id and start; it is freed when the run
// ends, and taken over when its process is gone or it is older than STALE_HOURS (a run killed without its cleanup).

import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';

const STALE_HOURS = 3;
const DEFAULT_SLOTS = 2;

/** How many runs may go at once: SFE_TEST_SLOTS (0: no limit), else DEFAULT_SLOTS. */
export function slotCount(env = process.env) {
    const asked = Number.parseInt(env.SFE_TEST_SLOTS ?? '', 10);
    return Number.isInteger(asked) && asked >= 0 ? asked : DEFAULT_SLOTS;
}

/** The folder of the slots' files: SFE_TEST_SLOTS_DIR, else `<temp>/sfe-test-slots`. */
export function slotFolder(env = process.env) {
    return env.SFE_TEST_SLOTS_DIR || path.join(os.tmpdir(), 'sfe-test-slots');
}

function alive(pid) {
    try {
        process.kill(pid, 0);
        return true;
    } catch (error) {
        return error.code === 'EPERM';
    }
}

/** A slot's file whose run is over: its process gone, too old, or unreadable (written half by a run killed then). */
export function isStale(file, now = Date.now()) {
    try {
        const { pid, started } = JSON.parse(fs.readFileSync(file, 'utf8'));
        return !alive(pid) || now - started > STALE_HOURS * 3600 * 1000;
    } catch (error) {
        return error.code !== 'ENOENT';
    }
}

/** Takes a free slot (or a stale one); null when all are held. */
export function tryTakeSlot({ folder = slotFolder(), count = slotCount(), label = '' } = {}) {
    fs.mkdirSync(folder, { recursive: true });
    for (let i = 0; i < count; i++) {
        const file = path.join(folder, `slot-${i}.json`);
        if (isStale(file)) fs.rmSync(file, { force: true });
        try {
            fs.writeFileSync(file, JSON.stringify({ pid: process.pid, started: Date.now(), label }), { flag: 'wx' });
            return file;
        } catch (error) {
            if (error.code !== 'EEXIST') throw error;
        }
    }
    return null;
}

/** Who holds the slots, for the waiting message. */
function holders(folder) {
    return fs
        .readdirSync(folder)
        .map(name => {
            try {
                return JSON.parse(fs.readFileSync(path.join(folder, name), 'utf8')).label || '?';
            } catch {
                return '?';
            }
        })
        .join(', ');
}

/**
 * Waits for a slot and returns the function freeing it (also freed when the process exits). No limit (count 0): no
 * slot, nothing to free.
 */
export async function takeSlot({ folder = slotFolder(), count = slotCount(), label = '', every = 5000 } = {}) {
    if (count === 0) return () => {};
    let file = tryTakeSlot({ folder, count, label });
    if (!file) console.log(`tests: waiting for one of ${count} test slots (held by: ${holders(folder)})`);
    while (!file) {
        await new Promise(resolve => setTimeout(resolve, every));
        file = tryTakeSlot({ folder, count, label });
    }
    const free = () => fs.rmSync(file, { force: true });
    process.once('exit', free);
    for (const signal of ['SIGINT', 'SIGTERM', 'SIGBREAK']) {
        process.once(signal, () => {
            free();
            process.exit(130);
        });
    }
    return free;
}

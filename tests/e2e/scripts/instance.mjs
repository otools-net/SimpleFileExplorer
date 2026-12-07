// The port and work folder of a run, shared by paths.ts, scripts/server.mjs and scripts/profile-client.mjs.
// SFE_E2E_PORT and SFE_E2E_WORK win. Otherwise the main checkout keeps port 5181 and <tmp>/sfe-e2e, and a git worktree
// (its `.git` is a file) gets its own port (5300-5899) and folder (<tmp>/sfe-e2e-<folder>-<hash>), both from a hash of
// its path: two worktrees running e2e at once no longer share a server, a build (SFE_E2E_SKIP_BUILD=1) or a report.
import crypto from 'node:crypto';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

export const repo = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '../../..');

function isWorktree(root) {
    try {
        return fs.statSync(path.join(root, '.git')).isFile();
    } catch {
        return false;
    }
}

/** The defaults for a checkout at `root`: `{ port, work }` (a number and an absolute path). */
export function instanceOf(root, tmp = os.tmpdir()) {
    if (!isWorktree(root)) return { port: 5181, work: path.join(tmp, 'sfe-e2e') };
    // Windows paths differ in case only between tools (c:\ and C:\): the same worktree gives the same hash.
    const key = path.resolve(root).toLowerCase();
    const hash = crypto.createHash('sha256').update(key).digest();
    const port = 5300 + (hash.readUInt32BE(0) % 600);
    const name = path.basename(root).replace(/[^A-Za-z0-9._-]/g, '_');
    return { port, work: path.join(tmp, `sfe-e2e-${name}-${hash.toString('hex').slice(0, 6)}`) };
}

const defaults = instanceOf(repo);

/** Build, library copy, database, caches, sign-in states, reports. */
export const work = path.resolve(process.env.SFE_E2E_WORK || defaults.work);
/** The app's port. */
export const port = Number(process.env.SFE_E2E_PORT || defaults.port);

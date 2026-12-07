// Where a run keeps its things, shared by the config, the server script and the setup: nothing goes into the repo.
import { spawnSync } from 'node:child_process';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { port, work } from './scripts/instance.mjs';

export const here = path.dirname(fileURLToPath(import.meta.url));
export const repo = path.resolve(here, '../..');

/**
 * Build, library copy, database, caches, sign-in states, reports (`work`) and the app's port: `SFE_E2E_WORK` and
 * `SFE_E2E_PORT`, else the checkout's own (scripts/instance.mjs: 5181 and `<tmp>/sfe-e2e` in the main checkout).
 */
export { port, work };
export const baseURL = `http://localhost:${port}/`;
export const setupCode = 'e2e-setup-code-1';

export const auth = (account: string) => path.join(work, 'auth', `${account}.json`);
/** Where the app writes the e-mail it sends, as `.eml` files (scripts/server.mjs: the folder transport). */
export const mailFolder = path.join(work, 'data', 'mail');
/** The copy of tests/samples/library the app serves (scripts/server.mjs). */
export const library = path.join(work, 'library');

/** The accounts the setup makes (`setup/global-setup.ts`); specs pick one with `test.use({ account })`. */
export const accounts = {
    admin: { userName: 'admin', password: 'admin-password-1' },
    sam: { userName: 'sam', password: 'sam-password-1' },
} as const;
export type Account = keyof typeof accounts;

/**
 * ffmpeg for the `@ffmpeg` specs (trickplay, conversion): `SFE_E2E_FFMPEG`, else `SFE_TEST_FFMPEG` (the backend
 * tests'), else `ffmpeg` on the PATH; null when it doesn't run (the specs skip). Found once by the config, which sets
 * `SFE_E2E_FFMPEG` for the server script and the workers (empty: none).
 */
export const ffmpeg: string | null = (() => {
    const configured = process.env.SFE_E2E_FFMPEG ?? process.env.SFE_TEST_FFMPEG;
    if (configured === '') return null;
    const candidate = configured ?? 'ffmpeg';
    return spawnSync(candidate, ['-version'], { stdio: 'ignore' }).status === 0 ? candidate : null;
})();

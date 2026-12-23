// Regenerates the documentation screenshots (docs/images) from scratch, in one go:
//   build the app → sample library → start the app on it → seed (setup, tags, accounts, trickplay...) → shots → stop.
//
//   node run.mjs [--ffmpeg <path>] [--work <dir>] [--port 5093] [--skip-build] [--shots-only] [--stall 5] [scene...]
//
// --ffmpeg      ffmpeg for thumbnails, trickplay, similar videos and durations; else env FFMPEG, else `ffmpeg` on the
//               PATH, else none (video tiles show an icon, trickplay stays empty: avoid for real docs)
// --work        scratch folder for the build, library, database and caches (default <tmp>/sfe-docs); emptied unless
//               --shots-only
// --shots-only  reuses the library and database of an earlier run: starts the app and takes the shots only (refused
//               when that database belongs to an earlier version of SFE: the app would wait on its update page)
// --serve       starts the app on the last run's data (as --shots-only) and waits until stopped, taking no shots:
//               run `node shots.mjs <scene>` against it with SFE_URL and SFE_LIBRARY while working on a scene
// --stall       minutes without a new screenshot, nor output, before seeding or a scene counts as stuck: the step is
//               stopped and the run fails, naming the last screenshot (default 5; 0: never)
// scene...      only these scenes of shots.mjs (default: all), or `update-page`: the update page, on a copy of the
//               database marked as belonging to an earlier version, served by a second app on the next port; or
//               `share-page`: the page of a share link, on a copy of the database served in External mode (shares
//               answer nothing in Local mode) by a second app on the port after that
import { spawn, spawnSync } from 'node:child_process';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { DatabaseSync } from 'node:sqlite';
import { launch, sleep } from './cdp.mjs';
import { libraryFolder as sampleLibrary, libraryIsCurrent } from '../samples/samples.mjs';

const here = path.dirname(fileURLToPath(import.meta.url));
const repo = path.resolve(here, '../../..');
const args = process.argv.slice(2);
const option = name => { const i = args.indexOf(name); if (i < 0) return undefined; const [, value] = args.splice(i, 2); return value; };
const flag = name => { const i = args.indexOf(name); if (i >= 0) args.splice(i, 1); return i >= 0; };
const ffmpeg = option('--ffmpeg') ?? process.env.FFMPEG ?? onPath('ffmpeg');
const work = path.resolve(option('--work') ?? path.join(os.tmpdir(), 'sfe-docs'));
const port = option('--port') ?? '5093';
const skipBuild = flag('--skip-build');
const serve = flag('--serve');
const shotsOnly = flag('--shots-only') || serve;
const stallMinutes = Number(option('--stall') ?? '5');
const images = path.join(repo, 'docs/images');
const updatePage = args.length === 0 || args.includes('update-page');
const sharePage = args.length === 0 || args.includes('share-page');
const scenes = args.filter(scene => scene !== 'update-page' && scene !== 'share-page');
const url = `http://localhost:${port}/`;
const setupCode = 'doc-screenshots-setup';
const library = path.join(work, 'library');
const data = path.join(work, 'data');
const build = path.join(work, 'build');

/** The full path of a program on the PATH, or undefined. */
function onPath(program) {
    const r = spawnSync(process.platform === 'win32' ? 'where' : 'which', [program], { encoding: 'utf8' });
    return r.status === 0 ? r.stdout.split(/\r?\n/)[0].trim() || undefined : undefined;
}
function step(title) { console.log(`\n== ${title}`); }

/** The screenshots written (or rewritten) since `since`, with their times. */
function writtenSince(since) {
    return fs.readdirSync(images).filter(name => name.endsWith('.png'))
        .map(name => ({ name, time: fs.statSync(path.join(images, name)).mtimeMs }))
        .filter(image => image.time >= since);
}

/**
 * Runs a script of this folder, watched: each screenshot it writes is printed as it lands (`  + name`), and a script
 * that writes no screenshot and prints nothing for `--stall` minutes is stopped (a page waiting for something that
 * never comes: a dialog, an update page, a selector that no longer matches) and the run fails.
 */
function node(script, ...scriptArgs) {
    return new Promise((resolve, reject) => {
        const started = Date.now();
        const child = spawn(process.execPath, [path.join(here, script), ...scriptArgs], {
            stdio: ['ignore', 'pipe', 'pipe'], env: { ...process.env, SFE_URL: url, SFE_SETUP_CODE: setupCode, SFE_LIBRARY: library, ...(ffmpeg ? { FFMPEG: ffmpeg } : {}) },
        });
        let active = Date.now();
        const seen = new Map();
        let last = null;
        const forward = target => chunk => { active = Date.now(); target.write(chunk); };
        child.stdout.on('data', forward(process.stdout));
        child.stderr.on('data', forward(process.stderr));
        const report = () => {
            for (const image of writtenSince(started)) {
                if (seen.get(image.name) === image.time)
                    continue;
                seen.set(image.name, image.time);
                last = image.name;
                active = Date.now();
                console.log(`  + ${image.name}`);
            }
        };
        const watch = setInterval(() => {
            report();
            if (stallMinutes > 0 && Date.now() - active > stallMinutes * 60_000) {
                clearInterval(watch);
                child.kill();
                reject(new Error(`${script} stalled: nothing for ${stallMinutes} minutes${last ? ` after ${last}` : ''}. `
                    + `See ${path.join(work, 'app.log')}; a page may wait for something that never comes.`));
            }
        }, 2000);
        child.on('exit', code => {
            clearInterval(watch);
            // Those written since the last look.
            report();
            if (code === 0)
                resolve();
            else
                reject(new Error(`${script} failed (exit ${code})`));
        });
    });
}

if (ffmpeg && !fs.existsSync(ffmpeg)) throw new Error(`no ffmpeg at ${ffmpeg}`);
console.log(ffmpeg ? `ffmpeg: ${ffmpeg}`
    : 'WARNING: no ffmpeg (--ffmpeg, env FFMPEG or PATH): video tiles show an icon, trickplay and similar videos stay empty');
if (!shotsOnly) {
    fs.rmSync(library, { recursive: true, force: true });
    fs.rmSync(data, { recursive: true, force: true });
}
fs.mkdirSync(data, { recursive: true });

if (!skipBuild) {
    step('build');
    const dotnetBuild = () => spawnSync('dotnet', ['build', path.join(repo, 'src/Sfe.Api'), '--artifacts-path', build, '-v', 'q', '-nologo'], { stdio: 'inherit', shell: true });
    // After a client change the first build fails once ("No file exists for the asset … wwwroot\chunk-….js": the static
    // web assets list still names the previous build's chunks); the second one works.
    if (dotnetBuild().status !== 0) {
        console.log('build failed: trying once more (stale static web assets after a client change)');
        if (dotnetBuild().status !== 0)
            throw new Error('build failed');
    }
}
const dll = path.join(build, 'bin/Sfe.Api/debug/Sfe.Api.dll');
if (!fs.existsSync(dll)) throw new Error(`no build at ${dll}: run without --skip-build`);

if (!shotsOnly) {
    step('sample library');
    // The committed copy (tests/samples/library) when it matches make-media.mjs and its helpers: copied in a second,
    // dated now. Otherwise made here, and the samples need updating (agents/tools/samples/update-samples.mjs).
    if (libraryIsCurrent()) {
        fs.cpSync(sampleLibrary, library, { recursive: true });
        console.log(`copied ${path.relative(repo, sampleLibrary)}`);
    } else {
        console.log('WARNING: tests/samples/library is older than make-media.mjs (or missing): making the library here; '
            + 'update the samples with node agents/tools/samples/update-samples.mjs --ffmpeg <path>');
        await node('make-media.mjs', library, ...(ffmpeg ? [ffmpeg] : []));
    }
}

/** The app on the sample library with the database, settings and caches of `folder`; resolves once it answers. */
async function startApp(appUrl, folder, log, mode = 'Local') {
    // The library folder, address and ffmpeg as the setup page saves them (not environment variables, which the
    // installation page would show locked).
    const installation = path.join(folder, 'installation.json');
    fs.writeFileSync(installation, JSON.stringify({
        Urls: appUrl.replace(/\/$/, ''),
        Sfe: { Mode: mode, Root: library, ...(ffmpeg ? { Thumbnails: { FfmpegPath: ffmpeg } } : {}) },
    }, null, 2));
    const app = spawn('dotnet', [dll, '--contentRoot', path.join(repo, 'src/Sfe.Api')], {
        cwd: work,
        stdio: ['ignore', fs.openSync(path.join(work, `${log}.log`), 'w'), fs.openSync(path.join(work, `${log}.err.log`), 'w')],
        env: {
            ...process.env,
            ASPNETCORE_ENVIRONMENT: 'Development',
            Sfe__InstallationFile: installation,
            Sfe__Setup__CodeFile: path.join(folder, 'setup-code.txt'),
            Sfe__Database__Provider: 'Sqlite',
            ConnectionStrings__Sfe: `Data Source=${path.join(folder, 'sfe.db')}`,
            Sfe__SettingsFile: path.join(folder, 'settings.json'),
            Sfe__Thumbnails__CacheDirectory: path.join(folder, 'cache'),
            Sfe__Security__KeysDirectory: path.join(folder, 'keys'),
            Sfe__Setup__Code: setupCode,
        },
    });
    for (let i = 0; i < 120; i++) {
        try { await fetch(appUrl + 'api/v1/migration'); return app; } catch { await sleep(500); }
    }
    app.kill();
    throw new Error(`the app didn't start: see ${path.join(work, `${log}.err.log`)}`);
}

/**
 * The update page: a copy of the seeded database said to belong to 1.35.0 (the page lists the changes since), served
 * by a second app, which changes nothing until the update is confirmed (it never is here).
 */
async function shootUpdatePage() {
    const folder = copyDatabase('update');
    const copy = new DatabaseSync(path.join(folder, 'sfe.db'));
    copy.exec(`UPDATE ServerProperties SET Value = '1.35.0' WHERE Key = 'Version'`);
    copy.close();

    const updateUrl = `http://localhost:${Number(port) + 1}/`;
    const app = await startApp(updateUrl, folder, 'update');
    try {
        const b = await launch({ width: 1280, height: 1000 });
        await b.goto(updateUrl, 3000);
        await b.waitFor('.migration-version');
        await b.eval(`document.querySelector('#migration-code').focus(); 1`);
        await b.type(setupCode);
        await sleep(500);
        await b.shot(path.join(repo, 'docs/images/update-page.png'));
        await b.close();
    } finally {
        app.kill();
    }
}

/** A copy of the seeded database, for a second app (`update`, `share`). */
function copyDatabase(name) {
    const folder = path.join(work, name);
    fs.rmSync(folder, { recursive: true, force: true });
    fs.mkdirSync(folder, { recursive: true });
    const source = new DatabaseSync(path.join(data, 'sfe.db'));
    source.exec(`VACUUM INTO '${path.join(folder, 'sfe.db').replaceAll("'", "''")}'`);
    source.close();
    return folder;
}

/**
 * The page of a share link as people without an account see it: a copy of the seeded database served in External
 * mode (shares answer nothing in Local mode), where the administrator turns shares on and makes the links through the
 * API (as the share dialog will); then a browser that never signed in opens them, on a computer and on a phone.
 */
async function shootSharePage() {
    const folder = copyDatabase('share');
    const shareUrl = `http://localhost:${Number(port) + 2}/`;
    const app = await startApp(shareUrl, folder, 'share', 'External');
    try {
        const owner = await launch({ width: 1280, height: 800 });
        await owner.goto(shareUrl + 'login', 2000);
        const links = JSON.parse(await owner.eval(`(async () => {
            const headers = { 'Content-Type': 'application/json', 'X-SFE-Request': '1' };
            const call = (method, url, body) => fetch(url, { method, headers, body: JSON.stringify(body) });
            await call('POST', 'api/v1/session/login', { userName: 'admin', password: 'admin-password-1' });
            await call('PATCH', 'api/v1/settings?level=tenant', { values: { 'shares.enabled': true } });
            const make = async body => (await (await call('POST', 'api/v1/me/shares', body)).json()).link;
            return JSON.stringify({
                folder: await make({ path: 'Photos/2025 Mountains', label: 'Mountain weekend', downloadLimit: 20 }),
                password: await make({ path: 'Photos/Family', password: 'summer-picnic-25' }),
                drop: await make({ path: 'Photos/Family', uploadOnly: true, label: 'Photos of the picnic',
                    dropFileLimit: 500 * 1024 * 1024 }),
            });
        })()`));
        await shootOwnerSide(owner, shareUrl);
        await shootDropDialog(owner, shareUrl);
        await shootCollectionDialog(owner, shareUrl);
        await owner.close();
        const shoot = async (link, file, size, ready) => {
            const b = await launch(size);
            await b.goto(shareUrl + link, 3000);
            await b.waitFor(ready);
            await sleep(1500);
            await b.shot(path.join(repo, 'docs/images', file));
            await b.close();
        };
        await shoot(links.folder, 'share-page.png', { width: 1280, height: 800 }, 'article[data-share-path] img.loaded');
        await shoot(links.folder, 'share-page-phone.png', { width: 390, height: 844, mobile: true },
            'article[data-share-path] img.loaded');
        await shoot(links.password, 'share-password.png', { width: 1280, height: 800 }, '#share-password');
        await shootDropPage(launch, shareUrl + links.drop);
    } finally {
        app.kill();
    }
}

/**
 * The owner's side of share links, in the browser of the administrator who made the links: the share dialog from a
 * folder's menu, the link it made, then the lists of My account and of the administration, and the public link
 * settings.
 */
async function shootOwnerSide(b, shareUrl) {
    const shot = name => b.shot(path.join(repo, 'docs/images', name));
    await b.goto(shareUrl + '?path=Photos', 3000);
    await b.waitFor('[data-path="Photos/2024 Beach trip"]');
    await b.eval(`document.querySelector('[data-path="Photos/2024 Beach trip"]').dispatchEvent(new MouseEvent('contextmenu', { bubbles: true, cancelable: true, clientX: 420, clientY: 320 })); 1`);
    await b.waitFor('[data-entry="share"]');
    await b.click('[data-entry="share"]');
    await b.waitFor('dialog.share-dialog[open] [data-share-label]');
    await b.eval(`document.querySelector('[data-share-label]').focus(); 1`);
    await b.type('Beach trip 2024');
    await sleep(800);
    await shot('share-dialog.png');
    await b.click('[data-share-save]');
    await b.waitFor('[data-share-qr]');
    await sleep(800);
    await shot('share-link-ready.png');
    await b.goto(shareUrl + 'admin?section=account&page=links', 3000);
    await b.waitFor('[data-share-row]');
    await sleep(800);
    await shot('account-public-links.png');
    await b.goto(shareUrl + 'admin?section=access&page=shares', 3000);
    await b.waitFor('[data-share-row]');
    await sleep(800);
    await shot('admin-public-links.png');
    await b.goto(shareUrl + 'admin?section=access&page=shareSettings', 3000);
    await b.waitFor('#settings-panel-shares input[type="checkbox"]:checked');
    await sleep(800);
    await shot('admin-share-settings.png');
}

/** The share dialog of a folder with "Guests can only send files" turned on, in the owner's browser. */
async function shootDropDialog(b, shareUrl) {
    await b.goto(shareUrl + '?path=Photos', 3000);
    await b.waitFor('[data-path="Photos/Family"]');
    await b.eval(`document.querySelector('[data-path="Photos/Family"]').dispatchEvent(new MouseEvent('contextmenu', { bubbles: true, cancelable: true, clientX: 420, clientY: 320 })); 1`);
    await b.waitFor('[data-entry="share"]');
    await b.click('[data-entry="share"]');
    await b.waitFor('dialog.share-dialog[open] [data-share-upload-only]');
    await b.click('[data-share-upload-only]');
    await b.waitFor('[data-share-drop-limit]');
    await b.eval(`document.querySelector('[data-share-label]').focus(); 1`);
    await b.type('Photos of the picnic');
    await sleep(800);
    await b.shot(path.join(repo, 'docs/images', 'share-dialog-drop.png'));
}

/** The share dialog of a collection, opened with Share… in its heading, in the owner's browser. */
async function shootCollectionDialog(b, shareUrl) {
    const make = {
        name: 'Best of the year',
        paths: ['Photos/2024 Beach trip/Sunset over the bay.jpg', 'Photos/2025 Mountains/Summit.jpg'],
    };
    const id = await b.eval(`fetch('api/v1/collections', { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-SFE-Request': '1' }, body: ${JSON.stringify(JSON.stringify(make))} }).then(r => r.json()).then(c => c.id)`);
    await b.goto(shareUrl + `?col=${id}`, 3000);
    await b.waitFor('[data-collection-link]');
    await b.click('[data-collection-link]');
    await b.waitFor('dialog.share-dialog[open] [data-share-collection]');
    await sleep(800);
    await b.shot(path.join(repo, 'docs/images', 'share-dialog-collection.png'));
}

/**
 * The page of a link that receives files, as a guest sees it once a few photos were dropped on it (made in the page:
 * a drop event carrying files, as a browser gives them).
 */
async function shootDropPage(launch, address) {
    const b = await launch({ width: 1280, height: 800 });
    await b.goto(address, 3000);
    await b.waitFor('[data-share-drop-zone]');
    await b.eval(`(() => {
        const files = new DataTransfer();
        for (const [name, size] of [['IMG_2041.jpg', 2400000], ['IMG_2042.jpg', 3100000], ['Picnic.mp4', 9000000]])
            files.items.add(new File([new Uint8Array(size)], name));
        const zone = document.querySelector('[data-share-drop-zone]');
        zone.dispatchEvent(new DragEvent('drop', { bubbles: true, cancelable: true, dataTransfer: files }));
        return 1;
    })()`);
    await b.waitFor('[data-share-drop-item][data-state="done"]');
    await sleep(2500);
    await b.shot(path.join(repo, 'docs/images', 'share-drop-page.png'));
    await b.close();
}

/** Seeding (unless --shots-only), the scenes, the update and share pages, then the link check. */
async function shoot() {
    if (!shotsOnly) {
        step('seed');
        await node('seed.mjs', library);
    }
    if (scenes.length || args.length === 0) {
        step('screenshots');
        await node('shots.mjs', ...scenes);
    }
    if (updatePage) {
        step('update page');
        await shootUpdatePage();
    }
    if (sharePage) {
        step('share page');
        await shootSharePage();
    }
    step('links');
    await node('check-links.mjs');
}

step(`app on ${url}`);
const app = await startApp(url, data, 'app');
try {
    // An earlier run's database made by an earlier version: the app only shows its update page, and every scene waits.
    const migration = await (await fetch(url + 'api/v1/migration')).json();
    if (migration.status !== 'none')
        throw new Error(`the database of the earlier run belongs to SFE ${migration.databaseVersion}, this is ${migration.appVersion}: run without --shots-only`);
    if (serve) {
        // For working on a scene: `node shots.mjs <scene>` (or a probe with cdp.mjs) against this app, until stopped.
        console.log(`serving the last run's data; run scenes with SFE_URL=${url} SFE_LIBRARY=${library}; Ctrl+C stops`);
        await new Promise(resolve => process.once('SIGINT', resolve));
    } else {
        await shoot();
    }
} finally {
    app.kill();
}
if (!serve) console.log(`\ndone: ${path.join(repo, 'docs/images')} (work folder ${work})`);

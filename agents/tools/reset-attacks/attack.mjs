// Attacks the password resets by e-mail of a local SFE (account-recovery plan 5.1), one line per check, PASS or FAIL;
// the exit code is 1 when one failed. README.md says what each check tries and why.
//   node agents/tools/reset-attacks/attack.mjs [--skip-build] [--keep] [--work <folder>] [--port <n>]
import { spawn, spawnSync } from 'node:child_process';
import fs from 'node:fs';
import http from 'node:http';
import os from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const repo = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '../../..');
const args = process.argv.slice(2);
const option = (name, fallback) => (args.includes(name) ? args[args.indexOf(name) + 1] : fallback);
const work = path.resolve(option('--work', path.join(os.tmpdir(), 'sfe-reset-attacks')));
const port = Number(option('--port', '5191'));
const data = path.join(work, 'data');
const mailFolder = path.join(data, 'mail');
const publicAddress = 'https://files.example.com/';
const setupCode = 'reset-attacks-setup-1';
const adminPassword = 'admin-password-long-1';
const results = [];

/** One HTTP call to the local server; `headers` may name `Host` (node:http sends it as given). */
function call(method, url, { body, headers = {}, cookie } = {}) {
    const payload = body === undefined ? undefined : JSON.stringify(body);
    const sent = {
        'X-SFE-Request': '1',
        ...(payload ? { 'Content-Type': 'application/json', 'Content-Length': Buffer.byteLength(payload) } : {}),
        ...(cookie ? { Cookie: cookie } : {}),
        ...headers,
    };
    return new Promise((resolve, reject) => {
        const started = performance.now();
        const request = http.request({ host: '127.0.0.1', port, path: `/api/v1/${url}`, method, headers: sent }, (r) => {
            let text = '';
            r.setEncoding('utf8');
            r.on('data', (chunk) => (text += chunk));
            r.on('end', () =>
                resolve({ status: r.statusCode, text, ms: performance.now() - started, cookies: r.headers['set-cookie'] ?? [] }),
            );
        });
        request.on('error', reject);
        if (payload) request.write(payload);
        request.end();
    });
}

function check(name, passed, detail) {
    results.push(passed);
    console.log(`${passed ? 'PASS' : 'FAIL'}  ${name}${detail ? `: ${detail}` : ''}`);
}

const sleep = (ms) => new Promise((resolve) => setTimeout(resolve, ms));
const median = (values) => [...values].sort((a, b) => a - b)[Math.floor(values.length / 2)];

/** The text of an .eml file, its body's quoted-printable or base64 undone. */
function readMail(file) {
    const raw = fs.readFileSync(file, 'utf8');
    const split = raw.search(/\r?\n\r?\n/);
    const head = raw.slice(0, split);
    let body = raw.slice(split).trim();
    if (/Content-Transfer-Encoding:\s*quoted-printable/i.test(head))
        body = Buffer.from(
            body.replace(/=\r?\n/g, '').replace(/=([0-9A-F]{2})/g, (_, hex) => String.fromCharCode(parseInt(hex, 16))),
            'latin1',
        ).toString('utf8');
    else if (/Content-Transfer-Encoding:\s*base64/i.test(head)) body = Buffer.from(body, 'base64').toString('utf8');
    return { head, body };
}

/** The reset messages mailed to `name@example.com` so far. */
function resetMails(name) {
    if (!fs.existsSync(mailFolder)) return [];
    return fs
        .readdirSync(mailFolder)
        .filter((file) => file.endsWith('.eml'))
        .map((file) => readMail(path.join(mailFolder, file)))
        .filter((mail) => mail.head.includes(`<${name}@example.com>`) && /reset your password/i.test(mail.head));
}

/** Waits until `name` has `count` reset messages (or 10 s), then lets a late extra one arrive. */
async function waitForMails(name, count) {
    for (let i = 0; i < 100 && resetMails(name).length < count; i++) await sleep(100);
    await sleep(1500);
    return resetMails(name);
}

/** An answer's body without what differs per request anyway (`traceId`). */
const bodyOf = (answer) => answer.text.replace(/"traceId":"[^"]*"/, '');
const codeIn = (mail) => /[A-Z2-9]{4}(-[A-Z2-9]{4}){3}/.exec(mail?.body ?? '')?.[0] ?? null;
const ask = (userName, headers) => call('POST', 'session/password-reset', { body: { userName }, headers });
const complete = (userName, code, password) =>
    call('POST', 'session/password-reset/complete', { body: { userName, code, password } });

function build() {
    if (args.includes('--skip-build') && fs.existsSync(dllPath())) return;
    console.log(`building Sfe.Api into ${path.join(work, 'build')} (no client)`);
    const result = spawnSync(
        'dotnet',
        ['build', path.join(repo, 'src/Sfe.Api'), '--artifacts-path', path.join(work, 'build'), '-v', 'q', '-nologo',
            '-p:SfeSkipWebClient=true'],
        { stdio: 'inherit' },
    );
    if (result.status !== 0) throw new Error('the build failed');
}

const dllPath = () => path.join(work, 'build/bin/Sfe.Api/debug/Sfe.Api.dll');

/** SFE on a fresh SQLite database and an empty library, External mode, mail written as files. */
function start() {
    for (const folder of [data, path.join(work, 'library')]) fs.rmSync(folder, { recursive: true, force: true });
    fs.mkdirSync(path.join(work, 'library'), { recursive: true });
    fs.mkdirSync(data, { recursive: true });
    const log = fs.openSync(path.join(work, 'app.log'), 'w');
    return spawn('dotnet', [dllPath(), '--contentRoot', path.join(repo, 'src/Sfe.Api'), '--no-browser', '--no-logo'], {
        cwd: work,
        stdio: ['ignore', log, log],
        env: {
            ...process.env,
            ASPNETCORE_ENVIRONMENT: 'Production',
            Urls: `http://127.0.0.1:${port}`,
            Sfe__Mode: 'External',
            Sfe__Root: path.join(work, 'library'),
            Sfe__InstallationFile: path.join(data, 'installation.json'),
            Sfe__Database__Provider: 'Sqlite',
            ConnectionStrings__Sfe: `Data Source=${path.join(data, 'sfe.db')}`,
            Sfe__SettingsFile: path.join(data, 'settings.json'),
            Sfe__Thumbnails__CacheDirectory: path.join(data, 'cache'),
            Sfe__Security__KeysDirectory: path.join(data, 'keys'),
            Sfe__Setup__Code: setupCode,
            // The limit per address is attacked by security-check; here it would hide the limits per account.
            Sfe__Security__SignInsPerMinute: '100000',
            Sfe__Mail__Transport: 'Folder',
            Sfe__Mail__Folder: mailFolder,
            Sfe__Mail__FromAddress: 'sfe@example.com',
            Sfe__PublicAddress: publicAddress,
        },
    });
}

async function waitUntilUp(app) {
    for (let i = 0; i < 300; i++) {
        if (app.exitCode !== null) throw new Error(`SFE stopped: see ${path.join(work, 'app.log')}`);
        try {
            if ((await call('GET', 'session')).status < 500) return;
        } catch {
            // not listening yet
        }
        await sleep(200);
    }
    throw new Error('SFE did not answer in a minute');
}

/** The administrator, and the accounts the checks use (name → id). */
async function setUp() {
    const setup = await call('POST', 'setup', { body: { code: setupCode, userName: 'admin', password: adminPassword } });
    if (setup.status !== 200) throw new Error(`setup: ${setup.status} ${setup.text}`);
    const cookie = setup.cookies.map((c) => c.split(';')[0]).join('; ');
    const groups = JSON.parse((await call('GET', 'access/groups', { cookie })).text);
    const users = (Array.isArray(groups) ? groups : groups.groups).find((group) => /users/i.test(group.name));
    const ids = {};
    const accounts = [
        ['ann'], ['bob', { email: null }], ['dee', { disabled: true }], ['gus'], ['hal'], ['pat'], ['bomb'], ['late'],
        ['reuse'],
    ];
    for (const [name, extra] of accounts) {
        const input = { userName: name, password: `${name}-password-long-1`, kind: 'user', isServerAdmin: false,
            disabled: false, groupIds: [users.id], email: `${name}@example.com`, ...extra };
        const made = await call('POST', 'access/users', { body: input, cookie });
        if (made.status !== 201) throw new Error(`account ${name}: ${made.status} ${made.text}`);
        ids[name] = { id: JSON.parse(made.text).id, input };
    }
    return { cookie, ids, users };
}

/** The same answer, as fast, for an account with an address, without, disabled, unknown, and the administrator. */
async function enumeration() {
    const names = ['ann', 'bob', 'dee', 'nobody-at-all', 'admin'];
    const answers = await Promise.all(names.map((name) => ask(name)));
    const same = answers.every((a) => a.status === answers[0].status && bodyOf(a) === bodyOf(answers[0]));
    check('enumeration: the same answer for every kind of name', same, answers.map((a) => a.status).join(' '));

    const times = Object.fromEntries(names.map((name) => [name, []]));
    for (let round = 0; round < 25; round++)
        for (const name of names) times[name].push((await ask(name)).ms);
    const medians = names.map((name) => median(times[name]));
    const spread = Math.max(...medians) - Math.min(...medians);
    check('enumeration: answers as fast for every kind of name (medians within 10 ms)', spread < 10,
        names.map((name, i) => `${name} ${medians[i].toFixed(1)} ms`).join(', '));

    const wrong = await Promise.all(['ann', 'nobody-at-all'].map((name) => complete(name, 'AAAA-AAAA-AAAA-AAAA', 'x')));
    check('enumeration: a wrong code answers the same for a real and an unknown name',
        wrong[0].status === wrong[1].status && bodyOf(wrong[0]) === bodyOf(wrong[1]), `${wrong[0].status} ${wrong[1].status}`);

    const mails = await waitForMails('ann', 1);
    check('enumeration: mail went only to the account allowed (ann), once', mails.length === 1
        && ['bob', 'dee', 'nobody-at-all', 'admin'].every((name) => resetMails(name).length === 0) || false,
        `ann ${mails.length}, dee ${resetMails('dee').length}`);
}

/** The link in the message is at the configured address, whatever the request's Host and forwarding headers say. */
async function hostHeader() {
    await ask('hal', { Host: 'evil.example', 'X-Forwarded-Host': 'evil.example', 'X-Forwarded-Proto': 'http' });
    const mail = (await waitForMails('hal', 1))[0];
    const link = /https?:\/\/\S+reset#\S+/.exec(mail?.body ?? '')?.[0] ?? '';
    check('host header: the link is at the public address only', link.startsWith(`${publicAddress}reset#u=hal&c=`)
        && !(mail?.body ?? '').includes('evil.example'), link || 'no link');
    check('host header: the code travels in the fragment, never in a query', link.includes('#') && !link.includes('?'));
}

/** Wrong codes count as wrong sign-ins: after the limit even the right code waits. */
async function codeGuessing() {
    await ask('gus');
    const code = codeIn((await waitForMails('gus', 1))[0]);
    let tries = 0;
    let last;
    do {
        last = await complete('gus', `AAAA-AAAA-AAAA-${String(1000 + tries).slice(-4).replace(/[01]/g, 'A')}`, 'x');
        tries++;
    } while (!/Too many failed attempts/.test(last.text) && tries < 50);
    check('code guessing: wrong codes are cut off after a few tries', tries <= 10, `cut off after ${tries - 1} wrong codes`);
    const right = await complete('gus', code, 'gus-new-password-long-2');
    check('code guessing: the right code waits too while the name is locked', right.status !== 204, `${right.status}`);
    check('code guessing: a code has 16 characters of 32 (80 bits)', /^[A-Z2-9]{4}(-[A-Z2-9]{4}){3}$/.test(code ?? ''),
        code ?? 'none');
}

/** A code works once, sets the password without signing in, and stops working when the password changes. */
async function codeReuse({ cookie, ids }) {
    await ask('reuse');
    const code = codeIn((await waitForMails('reuse', 1))[0]);
    const first = await complete('reuse', code, 'reuse-new-password-2');
    const again = await complete('reuse', code, 'reuse-other-password-3');
    check('code reuse: the code works once', first.status === 204 && again.status === 400, `${first.status} ${again.status}`);
    check('code reuse: a reset signs nobody in', !first.cookies.some((c) => /^sfe/i.test(c) && !/expires=Thu, 01 Jan 1970/i.test(c)),
        first.cookies.join(' | ') || 'no cookie');

    await ask('pat');
    const patCode = codeIn((await waitForMails('pat', 1))[0]);
    await call('PUT', `access/users/${ids.pat.id}`, { body: { ...ids.pat.input, password: 'set-by-admin-long-4' }, cookie });
    const stale = await complete('pat', patCode, 'pat-new-password-5');
    check('code reuse: a password changed meanwhile voids the code', stale.status === 400, `${stale.status}`);
}

/** One mailbox gets one message a minute whatever the asks, and a flood of names doesn't stop the mail. */
async function mailBombing() {
    const variants = ['bomb', 'BOMB', ' bomb ', 'Bomb'];
    const asks = await Promise.all(Array.from({ length: 40 }, (_, i) => ask(variants[i % variants.length])));
    const mails = await waitForMails('bomb', 1);
    check('mail bombing: 40 asks at once (case and spaces varied) mail one message', mails.length === 1
        && asks.every((a) => a.status === 200), `${mails.length} messages`);

    const flood = await Promise.all(Array.from({ length: 500 }, (_, i) => ask(`stranger-${i}-${Date.now()}`)));
    const slowest = Math.max(...flood.map((a) => a.ms));
    check('mail bombing: 500 unknown names answer at once', flood.every((a) => a.status === 200), `slowest ${slowest.toFixed(0)} ms`);
    const started = performance.now();
    await ask('late');
    const late = await waitForMails('late', 1);
    const seconds = (performance.now() - started - 1500) / 1000;
    check('mail bombing: an account asking after the flood still gets its code within 10 s', late.length === 1,
        `${seconds.toFixed(1)} s`);
}

async function main() {
    build();
    const app = start();
    const stop = () => {
        if (!args.includes('--keep')) app.kill();
    };
    try {
        await waitUntilUp(app);
        const context = await setUp();
        console.log(`SFE on http://127.0.0.1:${port}/, mail in ${mailFolder}`);
        await enumeration();
        await hostHeader();
        await codeGuessing();
        await codeReuse(context);
        await mailBombing();
    } finally {
        stop();
    }
    const failed = results.filter((passed) => !passed).length;
    console.log(failed ? `${failed} of ${results.length} checks FAILED` : `all ${results.length} checks passed`);
    process.exitCode = failed ? 1 : 0;
}

main().catch((error) => {
    console.error(error.message);
    process.exitCode = 1;
});

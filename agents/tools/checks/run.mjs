#!/usr/bin/env node
// The checks of the GitHub workflows, run here before a push or a tag (README.md beside this file): what
// .github/workflows/checks.yml and dependencies.yml run, in their order, plus the texts' source file. Prints one line
// per check and, for a failed one, the end of its output; the whole output of each goes to a log file in the temp
// folder. Exit code 1 when one failed.
//
//   node agents/tools/checks/run.mjs                 # every check
//   node agents/tools/checks/run.mjs server client   # some groups: server, client, texts, dependencies
import { spawn } from 'node:child_process';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..', '..', '..');
const web = path.join(root, 'src', 'Sfe.Web');

/** The checks, by group, as the workflows run them (the same commands, from the same folders). */
const CHECKS = [
    { group: 'server', name: 'C# layout (CSharpier)', cwd: root, command: 'dotnet csharpier check .' },
    {
        group: 'server',
        name: 'Build without warnings',
        cwd: root,
        command: 'dotnet build Sfe.slnx -c Release --nologo --no-incremental -p:SfeSkipWebClient=true -warnaserror',
    },
    {
        group: 'server',
        name: 'C# style of .editorconfig',
        cwd: root,
        command: 'dotnet format style Sfe.slnx --verify-no-changes --severity warn --no-restore',
    },
    {
        group: 'server',
        name: 'C# analyzer rules',
        cwd: root,
        command: 'dotnet format analyzers Sfe.slnx --verify-no-changes --severity warn --no-restore',
    },
    { group: 'client', name: 'Layout (Prettier)', cwd: web, command: 'npm run format:check' },
    { group: 'client', name: 'Lint (ESLint)', cwd: web, command: 'npm run lint' },
    {
        group: 'client',
        name: 'Sizes no worse than the baseline',
        cwd: root,
        command: 'node agents/tools/readability/measure.mjs --check',
    },
    { group: 'texts', name: 'Texts source file up to date', cwd: root, command: 'node agents/tools/i18n/extract.mjs --check' },
    {
        group: 'dependencies',
        name: 'Vulnerable NuGet packages',
        cwd: root,
        command: 'dotnet list Sfe.slnx package --vulnerable --include-transitive',
        // The command answers 0 either way: a project with findings says so in its output.
        failsWhen: (output) => output.includes('has the following vulnerable packages'),
    },
    { group: 'dependencies', name: 'Vulnerable npm packages (web client)', cwd: web, command: 'npm audit --omit=dev' },
];

const groups = process.argv.slice(2);
const unknown = groups.filter((g) => !CHECKS.some((c) => c.group === g));
if (unknown.length) {
    console.error(`Unknown group(s): ${unknown.join(', ')}. Groups: server, client, texts, dependencies.`);
    process.exit(2);
}
const chosen = groups.length ? CHECKS.filter((c) => groups.includes(c.group)) : CHECKS;
const logs = path.join(os.tmpdir(), 'sfe-checks', new Date().toISOString().replace(/[:.]/g, '-'));
fs.mkdirSync(logs, { recursive: true });
console.log(`Logs: ${logs}`);

let failed = 0;
for (const [index, check] of chosen.entries()) {
    const started = Date.now();
    const { code, output } = await run(check);
    const log = path.join(logs, `${String(index + 1).padStart(2, '0')}-${check.group}.log`);
    fs.writeFileSync(log, output);
    const ok = code === 0 && !check.failsWhen?.(output);
    const seconds = Math.round((Date.now() - started) / 1000);
    console.log(`${ok ? 'ok    ' : 'FAILED'} ${check.name} (${seconds} s)`);
    if (!ok) {
        failed++;
        const lines = output.trimEnd().split('\n');
        console.log(lines.slice(-25).map((line) => `         ${line}`).join('\n'));
        console.log(`         (whole output: ${log})`);
    }
}
console.log(failed ? `${failed} of ${chosen.length} check(s) failed.` : `All ${chosen.length} checks passed.`);
process.exit(failed ? 1 : 0);

function run(check) {
    return new Promise((resolve) => {
        const child = spawn(check.command, { cwd: check.cwd, shell: true, env: process.env });
        let output = '';
        child.stdout.on('data', (data) => (output += data));
        child.stderr.on('data', (data) => (output += data));
        child.on('error', (error) => resolve({ code: 1, output: `${output}${error.message}\n` }));
        child.on('close', (code) => resolve({ code, output }));
    });
}

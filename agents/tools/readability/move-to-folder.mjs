#!/usr/bin/env node
// Moves C# files into a subfolder of their folder and makes their namespace follow it (phase 9 of the readability
// plan): `git mv`, the namespace line, a `using` in each file that saw the moved types through the old namespace,
// qualified names (`Access.AccessService`, crefs, `typeof`) rewritten, and the moved classes recorded in
// `src/Sfe.Core/Logs/MovedLogCategories.cs` (log levels of users' `Logging` keys keep applying). README.md says how.
//
//   node agents/tools/readability/move-to-folder.mjs <target folder> <file.cs>... [--dry-run]
//
// Every file must sit directly in the target's parent folder or above it, in one folder. Then build, and remove the
// usings added for nothing: dotnet format style Sfe.slnx --diagnostics IDE0005 --severity warn.
import { execFileSync } from 'node:child_process';
import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const repo = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '../../..');
const logMap = 'src/Sfe.Core/Logs/MovedLogCategories.cs';
const marker = '// move-to-folder.mjs: entries below';
// Generated code and history: not rewritten (EF snapshots name old types in strings; that is history).
const untouched = [/\/Migrations\//, /\/AccessMigrations\//, /^src\/Sfe\.Client\/Generated\//];

const args = process.argv.slice(2);
const dryRun = args.includes('--dry-run');
const [targetArg, ...fileArgs] = args.filter((a) => a !== '--dry-run');
if (!targetArg || fileArgs.length === 0) {
    console.error('usage: move-to-folder.mjs <target folder> <file.cs>... [--dry-run]');
    process.exit(2);
}

const rel = (p) => path.relative(repo, path.resolve(p)).split(path.sep).join('/');
const target = rel(targetArg);
const files = fileArgs.map(rel);
const source = path.posix.dirname(files[0]);
fail(
    files.some((f) => path.posix.dirname(f) !== source),
    'the files must all be in one folder',
);
fail(!target.startsWith(source + '/'), `${target} is not a subfolder of ${source}`);
fail(
    files.some((f) => !f.endsWith('.cs')),
    'only C# files are moved by this tool',
);
const subNamespace = target
    .slice(source.length + 1)
    .split('/')
    .join('.');

const read = (f) => readFileSync(path.join(repo, f), 'utf8');
const write = (f, text) => !dryRun && writeFileSync(path.join(repo, f), text);
const tracked = execFileSync('git', ['ls-files', '*.cs'], { cwd: repo, encoding: 'utf8' })
    .split('\n')
    .filter((f) => f && /^(src|tests)\//.test(f));

// What moves: each file's namespace and the types it declares at the top level.
const namespaceOf = (text) => /^namespace\s+([\w.]+)\s*;/m.exec(text)?.[1];
const typeDeclaration =
    /^(?:(?:public|internal|private|protected|sealed|static|partial|abstract|readonly|file|unsafe|ref|new)\s+)*(class|record(?:\s+struct|\s+class)?|struct|interface|enum)\s+(\w+)(<)?/gm;
const moved = new Map(); // type name -> { generic, kind, partial }
// Extension methods of the moved types: a call (`api.MapFileEndpoints()`) names none of the types.
const extensions = new Set();
let oldNamespace;
for (const file of files) {
    const text = read(file);
    const ns = namespaceOf(text);
    fail(!ns, `${file} has no file-scoped namespace`);
    fail(oldNamespace && ns !== oldNamespace, `${file} is in ${ns}, not ${oldNamespace}`);
    oldNamespace = ns;
    for (const m of text.matchAll(typeDeclaration)) {
        const line = text.slice(text.lastIndexOf('\n', m.index) + 1, m.index);
        if (line.trim() !== '') continue; // nested types are indented; this keeps column-0 declarations only
        const partial = /\bpartial\b/.test(m[0]);
        moved.set(m[2], { kind: m[1], generic: Boolean(m[3]), partial });
    }
    for (const m of text.matchAll(/^\s+(?:public|internal)\s+static\s+[^=;{]*?\b(\w+)(?:<[^>(]*>)?\(\s*this\s/gm))
        extensions.add(m[1]);
}
const newNamespace = `${oldNamespace}.${subNamespace}`;

// A partial type whose other parts stay would be split across two namespaces.
for (const [name, type] of moved) {
    if (!type.partial) continue;
    const pattern = new RegExp(`^\\s*(?:\\w+\\s+)*partial\\s+(?:class|record|struct|interface)\\s+${name}\\b`, 'm');
    const left = tracked.filter(
        (f) => !files.includes(f) && namespaceOf(read(f)) === oldNamespace && pattern.test(read(f)),
    );
    fail(left.length > 0, `partial ${name} has parts left behind: ${left.join(', ')}`);
}

const names = [...moved.keys()];
const extensionCall = extensions.size > 0 ? `|\\.(?:${[...extensions].join('|')})\\s*[(<]` : '';
const word = new RegExp(`\\b(${names.join('|')})\\b${extensionCall}`);
const oldParts = oldNamespace.split('.');
// `Access.AccessService`, `Core.Access.AccessService`… up to the full name: each ending of the old namespace, then
// a moved type, not preceded by a word character or a dot.
// CSharpier may break a long qualified name before a dot: whitespace is allowed around each one.
const dot = '\\s*\\.\\s*';
const endings = oldParts.map((_, i) => oldParts.slice(i).map(escape).join(dot));
const qualified = new RegExp(`(?<![\\w.])((?:${endings.join('|')}))${dot}(${names.join('|')})\\b`, 'g');

const changed = [];
for (const file of tracked) {
    if (untouched.some((u) => u.test(file))) continue;
    const isMoved = files.includes(file);
    let text = read(file);
    const before = text;
    // The new part goes right before the type's name, keeping the layout around the dots.
    text = text.replace(qualified, (found, _, name) => `${found.slice(0, -name.length)}${subNamespace}.${name}`);
    if (isMoved) {
        text = text.replace(/^namespace\s+[\w.]+\s*;/m, `namespace ${newNamespace};`);
    } else if (needsUsing(text)) {
        text = addUsing(text, newNamespace);
    }
    if (text !== before) {
        changed.push(file);
        write(file, text);
    }
}

// Before the moves: it reads every tracked file at its current path.
const logged = recordMoves();
if (!dryRun) {
    mkdirSync(path.join(repo, target), { recursive: true });
    for (const file of files)
        execFileSync('git', ['mv', file, `${target}/${path.posix.basename(file)}`], { cwd: repo });
}

console.log(`${oldNamespace} -> ${newNamespace}: ${files.length} files, types ${names.join(', ')}`);
console.log(`rewritten: ${changed.length} files${dryRun ? ' (dry run: nothing written)' : ''}`);
for (const file of changed) console.log(`  ${file}`);
console.log(`log categories recorded: ${logged}`);

/** The file saw the moved types through the old namespace (its own, a child's, or a using) and names one. */
function needsUsing(text) {
    // No namespace (Program.cs's top-level statements): only its usings let it see the types.
    const ns = namespaceOf(text) ?? '';
    if (ns === newNamespace || ns.startsWith(newNamespace + '.')) return false;
    const sees =
        (ns !== '' && (ns === oldNamespace || ns.startsWith(oldNamespace + '.'))) ||
        new RegExp(`^\\s*(?:global\\s+)?using\\s+${escape(oldNamespace)}\\s*;`, 'm').test(text);
    if (!sees || new RegExp(`^using\\s+${escape(newNamespace)}\\s*;`, 'm').test(text)) return false;
    // Comments too: a cref names the type as code does.
    return word.test(text);
}

/** Adds `using <ns>;` among the file's usings (CSharpier and dotnet format order them). */
function addUsing(text, ns) {
    const eol = text.includes('\r\n') ? '\r\n' : '\n';
    const usings = [...text.matchAll(/^using\s+[\w.]+\s*;\r?$/gm)];
    if (usings.length === 0) return `using ${ns};${eol}${eol}${text}`;
    const after = usings.filter((u) => u[0].replace(/\r$/, '') < `using ${ns};`).at(-1);
    if (!after) return text.slice(0, usings[0].index) + `using ${ns};${eol}` + text.slice(usings[0].index);
    const end = after.index + after[0].length;
    return text.slice(0, end) + `${eol}using ${ns};` + text.slice(end);
}

/** Records each moved class of the server's projects: old full name to new (generic types have no plain name). */
function recordMoves() {
    if (!/^src\/Sfe\.(Core|Api)\//.test(source)) return 0;
    // Only a class something logs as has a category: ILogger<T> or CreateLogger<T>.
    const sources = tracked
        .filter((f) => f.startsWith('src/'))
        .map(read)
        .join('\n');
    const entries = [...moved]
        .filter(([, type]) => !type.generic && /class|record/.test(type.kind) && !/struct/.test(type.kind))
        .filter(([name]) => new RegExp(`(ILogger|CreateLogger)<${name}>`).test(sources))
        .map(([name]) => [`${oldNamespace}.${name}`, `${newNamespace}.${name}`]);
    const text = read(logMap);
    fail(!text.includes(marker), `${logMap} lost its marker line`);
    const eol = text.includes('\r\n') ? '\r\n' : '\n';
    const start = text.indexOf(marker) + marker.length;
    const end = text.indexOf('    };', start);
    // Entries as CSharpier left them (one line or two).
    const kept = [...text.slice(start, end).matchAll(/\["([\w.]+)"\]\s*=\s*"([\w.]+)"/g)].map((m) => [m[1], m[2]]);
    const all = new Map([...kept, ...entries]);
    const lines = [...all]
        .sort(([a], [b]) => a.localeCompare(b))
        .map(([from, to]) => `        ["${from}"] =${eol}            "${to}",${eol}`);
    write(logMap, text.slice(0, start) + eol + lines.join('') + text.slice(end));
    return entries.length;
}

function escape(s) {
    return s.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
}

function fail(condition, message) {
    if (condition) {
        console.error(`move-to-folder: ${message}`);
        process.exit(1);
    }
}

// Lists the client's exported functions that miss a doc comment (`/** … */`) or a stated return type, as
// agents/docs/development/readability.md asks ("Comments", "Angular and TypeScript"). Read-only. See README.md.
//
//   node agents/tools/readability/ts-exports.mjs                    # count per folder, most first
//   node agents/tools/readability/ts-exports.mjs --folder app/files # file:line, name and what is missing
//   node agents/tools/readability/ts-exports.mjs --docs | --returns # only one of the two checks
//
// An exported function is `export function f…` or `export const f = (…) => …` / `= function …`. Specs and
// testing helpers are left out.

import { execFileSync } from 'node:child_process';
import { readFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const repo = resolve(dirname(fileURLToPath(import.meta.url)), '../../..');
const clientRoot = 'src/Sfe.Web/src/';
const ts = createRequire(join(repo, 'src/Sfe.Web/package.json'))('typescript');

const args = process.argv.slice(2);
const folderIndex = args.indexOf('--folder');
const folder = folderIndex >= 0 ? args[folderIndex + 1].replace(/\/$/, '') : null;
const checks = {
    docs: !args.includes('--returns'),
    returns: !args.includes('--docs'),
};

const isExported = node => ts.getModifiers?.(node)?.some(m => m.kind === ts.SyntaxKind.ExportKeyword) ?? false;
const hasDoc = (node, text) =>
    (ts.getLeadingCommentRanges(text, node.pos) ?? []).some(r => text.startsWith('/**', r.pos));

/** The exported functions of one file, with what each misses. */
function findingsOf(file) {
    const text = readFileSync(join(repo, file), 'utf8');
    const source = ts.createSourceFile(file, text, ts.ScriptTarget.Latest, true);
    const findings = [];
    const add = (statement, name, fn) => {
        const missing = [];
        if (checks.docs && !hasDoc(statement, text)) missing.push('doc');
        if (checks.returns && !fn.type) missing.push('return type');
        if (missing.length === 0) return;
        const { line } = source.getLineAndCharacterOfPosition(statement.getStart(source));
        findings.push({ file, line: line + 1, name, missing });
    };
    // An overloaded function is documented on its first signature.
    let firstOverload = null;
    for (const statement of source.statements) {
        if (!isExported(statement)) continue;
        if (ts.isFunctionDeclaration(statement) && statement.name) {
            if (firstOverload?.name.text !== statement.name.text) firstOverload = statement;
            if (statement.body) add(firstOverload, statement.name.text, statement);
            continue;
        }
        if (!ts.isVariableStatement(statement)) continue;
        for (const declaration of statement.declarationList.declarations) {
            const init = declaration.initializer;
            if (!init || !(ts.isArrowFunction(init) || ts.isFunctionExpression(init))) continue;
            // A typed constant (`const f: Handler = …`) states its return type through its type.
            const fn = declaration.type ? { type: declaration.type } : init;
            add(statement, declaration.name.getText(source), fn);
        }
    }
    return findings;
}

const files = execFileSync('git', ['ls-files', '--', `${clientRoot}*.ts`], { cwd: repo, encoding: 'utf8' })
    .split('\n')
    .filter(f => f && !f.endsWith('.spec.ts') && !f.endsWith('.d.ts') && !f.includes('/testing/'));

const findings = files.flatMap(findingsOf);
const relative = file => file.slice(clientRoot.length);

if (folder !== null) {
    const inFolder = folder === '.' ? findings : findings.filter(f => relative(f.file).startsWith(`${folder}/`));
    for (const f of inFolder) console.log(`${f.file}:${f.line}  ${f.name}  (${f.missing.join(', ')})`);
    console.log(`${inFolder.length} functions`);
} else {
    const perFolder = new Map();
    for (const f of findings) {
        const key = dirname(relative(f.file));
        const counts = perFolder.get(key) ?? { doc: 0, 'return type': 0 };
        for (const m of f.missing) counts[m]++;
        perFolder.set(key, counts);
    }
    const rows = [...perFolder].sort((a, b) => b[1].doc + b[1]['return type'] - a[1].doc - a[1]['return type']);
    for (const [key, c] of rows) console.log(`${String(c.doc).padStart(4)} ${String(c['return type']).padStart(4)}  ${key}`);
    const total = findings.reduce((t, f) => {
        for (const m of f.missing) t[m]++;
        return t;
    }, { doc: 0, 'return type': 0 });
    console.log(`${String(total.doc).padStart(4)} ${String(total['return type']).padStart(4)}  total (doc, return type)`);
}

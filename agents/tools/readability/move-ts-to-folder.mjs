// Moves client items (a `.ts` with its `.spec.ts`, `.html` and `.css`) into a folder and rewrites every relative path
// that named them, in the moved files and in every other file of src/Sfe.Web/src.
//
//   node agents/tools/readability/move-ts-to-folder.mjs <target folder> <item>… [--dry-run]
//
// An item is a path without its extension (src/Sfe.Web/src/app/files/item-menu) or one of its files. Every string
// literal starting with `./` or `../` in a `.ts` file (imports, `export … from`, `import()`, `vi.mock`, `templateUrl`,
// `styleUrl`) and every `@import`/`url()` in a `.css` file is resolved against the files as they were; when it
// names a moved file, or sits in a moved file, it is written again from the new places. Literals that name no file
// (`'./?path=Docs'`) are left alone. Files move with `git mv`, so history follows.
import { execFileSync } from 'node:child_process';
import { existsSync, mkdirSync, readFileSync, readdirSync, statSync, writeFileSync } from 'node:fs';
import path from 'node:path';

const root = path.resolve(import.meta.dirname, '../../..');
const webSource = path.join(root, 'src/Sfe.Web/src');
const extensions = ['.spec.ts', '.ts', '.html', '.css'];

const args = process.argv.slice(2);
const dryRun = args.includes('--dry-run');
const [targetArg, ...itemArgs] = args.filter((a) => a !== '--dry-run');
if (!targetArg || itemArgs.length === 0) {
    console.error('usage: move-ts-to-folder.mjs <target folder> <item>… [--dry-run]');
    process.exit(2);
}
const target = path.resolve(root, targetArg);

/** Every file of an item: the base with each extension that exists. */
function filesOf(item) {
    const full = path.resolve(root, item);
    const base = extensions.reduce((b, ext) => (b.endsWith(ext) ? b.slice(0, -ext.length) : b), full);
    const found = extensions.map((ext) => base + ext).filter((f) => existsSync(f));
    if (found.length === 0) throw new Error(`no file for ${item}`);
    return found;
}

/** Old full path -> new full path, for every moved file. */
const moves = new Map();
for (const item of itemArgs) {
    for (const file of filesOf(item)) moves.set(file, path.join(target, path.basename(file)));
}
for (const to of moves.values()) {
    if (existsSync(to)) throw new Error(`already exists: ${path.relative(root, to)}`);
}

function walk(folder, found = []) {
    for (const name of readdirSync(folder)) {
        const full = path.join(folder, name);
        if (statSync(full).isDirectory()) walk(full, found);
        else if (name.endsWith('.ts') || name.endsWith('.css')) found.push(full);
    }
    return found;
}

/** The file a relative literal names, seen from `from` (old places); null when it names none. */
function resolve(from, literal) {
    const bare = path.resolve(path.dirname(from), literal);
    for (const candidate of [bare, bare + '.ts', path.join(bare, 'index.ts')]) {
        if (existsSync(candidate) && statSync(candidate).isFile()) return candidate;
    }
    return null;
}

/** The literal naming `file` from `from`, both at their new places, written as the old one was. */
function literalFor(from, file, old) {
    let relative = path.relative(path.dirname(from), file).split(path.sep).join('/');
    if (!old.endsWith('.ts') && relative.endsWith('.ts')) relative = relative.slice(0, -3);
    if (relative.endsWith('/index') && !old.endsWith('index')) relative = relative.slice(0, -'/index'.length);
    return relative.startsWith('.') ? relative : './' + relative;
}

const literal = /(['"])(\.\.?\/[^'"\s]*)\1/g;
const changed = [];
for (const file of walk(webSource)) {
    const text = readFileSync(file, 'utf8');
    const newFile = moves.get(file) ?? file;
    const rewritten = text.replace(literal, (whole, quote, spec) => {
        const named = resolve(file, spec);
        if (!named) return whole;
        const newNamed = moves.get(named) ?? named;
        if (newNamed === named && newFile === file) return whole;
        return quote + literalFor(newFile, newNamed, spec) + quote;
    });
    if (rewritten !== text) changed.push({ file, newFile, rewritten });
}

console.log(`${moves.size} files to ${path.relative(root, target)}; ${changed.length} files rewritten`);
for (const { newFile } of changed) console.log('  ' + path.relative(root, newFile).split(path.sep).join('/'));
if (dryRun) process.exit(0);

for (const { file, rewritten } of changed) writeFileSync(file, rewritten);
mkdirSync(target, { recursive: true });
for (const [from, to] of moves) {
    execFileSync('git', ['mv', path.relative(root, from), path.relative(root, to)], { cwd: root });
}

// Removes from the client's output (../Sfe.Api/wwwroot) the hashed files an earlier build left there: the build
// writes new chunk-*.js, main-*.js… beside the old ones and never deletes them. A file is kept when the current
// index.html reaches it, directly or through the files it reaches; only hashed top-level files are ever removed.
// Run by `npm run build` (postbuild), before the Sfe.Api build collects wwwroot.
// `node clean-output.mjs [folder] [--dry-run]` (the folder defaults to ../Sfe.Api/wwwroot).
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const args = process.argv.slice(2);
const dryRun = args.includes('--dry-run');
const here = path.dirname(fileURLToPath(import.meta.url));
const folder = path.resolve(args.find((a) => !a.startsWith('--')) ?? path.join(here, '../Sfe.Api/wwwroot'));
const hashed = /^(?:chunk|main|polyfills|styles|worker)-[A-Za-z0-9_-]+\.(?:js|css)(?:\.map)?$/;
const named = /(?:chunk|main|polyfills|styles|worker)-[A-Za-z0-9_-]+\.(?:js|css)/g;

const index = path.join(folder, 'index.html');
if (!fs.existsSync(index)) {
    console.log(`clean-output: no ${index}, nothing removed`);
    process.exit(0);
}

const top = fs.readdirSync(folder, { withFileTypes: true }).filter((e) => e.isFile());
// Roots: index.html and every top-level file without a hash (theme-boot.js, pdf-viewer.css…).
const roots = top.map((e) => e.name).filter((n) => !hashed.test(n) && /\.(?:html|js|css)$/.test(n));
const reached = new Set();
const queue = [...roots];
while (queue.length > 0) {
    const name = queue.pop();
    const file = path.join(folder, name);
    if (!fs.existsSync(file)) continue;
    for (const [found] of fs.readFileSync(file, 'utf8').matchAll(named)) {
        if (!reached.has(found)) {
            reached.add(found);
            queue.push(found);
        }
    }
}

if (![...reached].some((n) => n.startsWith('main-'))) {
    console.log('clean-output: index.html reaches no main-*.js, nothing removed');
    process.exit(0);
}

const stale = top.map((e) => e.name).filter((n) => hashed.test(n) && !reached.has(n.replace(/\.map$/, '')));
for (const name of stale) {
    if (!dryRun) fs.rmSync(path.join(folder, name), { force: true });
}
console.log(`clean-output: ${stale.length} old file(s) ${dryRun ? 'would be ' : ''}removed, ${reached.size} kept`);

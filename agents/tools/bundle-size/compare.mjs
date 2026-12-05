// What grew in the client's initial bundle between two builds: bytes per package / source folder and per file, from
// their stats files (`ng build --stats-json`), biggest change first.
// Usage: node compare.mjs <before>/browser-stats.json <after>/browser-stats.json [--top 40]
import fs from 'node:fs';

const [beforePath, afterPath, ...rest] = process.argv.slice(2);
if (!beforePath || !afterPath) {
    console.error('Usage: node compare.mjs <before>/browser-stats.json <after>/browser-stats.json [--top 40]');
    process.exit(1);
}
const top = Number(rest[rest.indexOf('--top') + 1]) || 40;
const slashes = (s) => s.split('\\').join('/');
// Inputs of a build made in another checkout show as `../../../<checkout>/src/Sfe.Web/node_modules/...`.
const named = (s) => slashes(s).replace(/^(\.\.\/)+.*?\/src\/Sfe\.Web\//, '');

// The initial files (main, polyfills and the chunks they import statically) and the bytes of each input in them.
function initialInputs(statsPath) {
    const { outputs } = JSON.parse(fs.readFileSync(statsPath, 'utf8'));
    const initial = new Set();
    const queue = Object.keys(outputs).filter((k) => /(^|\/)(main|polyfills)-[^/]+\.js$/.test(slashes(k)));
    while (queue.length) {
        const file = queue.pop();
        if (initial.has(file)) continue;
        initial.add(file);
        for (const i of outputs[file].imports ?? [])
            if (i.kind === 'import-statement' && outputs[i.path]) queue.push(i.path);
    }
    const byFile = {};
    for (const file of initial)
        for (const [input, { bytesInOutput }] of Object.entries(outputs[file].inputs))
            byFile[named(input)] = (byFile[named(input)] ?? 0) + bytesInOutput;
    return { files: initial.size, byFile };
}

function grouped(byFile) {
    const byGroup = {};
    for (const [name, bytes] of Object.entries(byFile)) {
        const group = name.match(/node_modules\/((@[^/]+\/)?[^/]+)/)?.[1] ?? name.split('/').slice(0, 4).join('/');
        byGroup[group] = (byGroup[group] ?? 0) + bytes;
    }
    return byGroup;
}

const kB = (n) => `${n >= 0 ? '+' : '-'}${(Math.abs(n) / 1024).toFixed(1).padStart(7)} kB`;
const mark = (was, is) => (was === undefined ? '  (new)' : is === undefined ? '  (gone)' : '');
function changes(before, after) {
    return [...new Set([...Object.keys(before), ...Object.keys(after)])]
        .map((k) => [k, (after[k] ?? 0) - (before[k] ?? 0)])
        .filter(([, d]) => d !== 0)
        .sort((a, b) => Math.abs(b[1]) - Math.abs(a[1]))
        .slice(0, top)
        .map(([k, d]) => `${kB(d)}  ${k}${mark(before[k], after[k])}`)
        .join('\n');
}

const before = initialInputs(beforePath);
const after = initialInputs(afterPath);
const total = (o) => Object.values(o).reduce((a, b) => a + b, 0);
const grown = total(after.byFile) - total(before.byFile);
console.log(`Initial files ${before.files} -> ${after.files}, inputs ${kB(grown)}`);
console.log(`\n== By package / source folder ==\n${changes(grouped(before.byFile), grouped(after.byFile))}`);
console.log(`\n== By file ==\n${changes(before.byFile, after.byFile)}`);

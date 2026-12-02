// Lists the design values the client's stylesheets repeat as literals, as agents/docs/development/readability.md asks
// ("CSS": a value used in several rules is a custom property). Read-only. See README.md.
//
//   node agents/tools/readability/css-values.mjs            # values in 2 rules or more, most first
//   node agents/tools/readability/css-values.mjs --where    # with file:line of each use
//
// Counted: colors (`#hex`, `rgb()`/`hsl()`, `color-mix()`) anywhere in a value, and whole values of `box-shadow`,
// `text-shadow`, `border-radius`, `z-index` and `transition`. Custom property definitions are where literals belong
// and are left out; `0`, `none`, `inherit`, `50%`, whole values using `var()`, a z-index under 10 (siblings of one
// component), and a declaration whose line ends with a comment (why its value stands alone) too.

import { execFileSync } from 'node:child_process';
import { readFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const repo = resolve(dirname(fileURLToPath(import.meta.url)), '../../..');
const where = process.argv.includes('--where');
const files = execFileSync('git', ['ls-files', '--', 'src/Sfe.Web/src/*.css'], { cwd: repo, encoding: 'utf8' })
    .split('\n')
    .filter(Boolean);

const WHOLE = /^(box-shadow|text-shadow|border-radius|z-index|transition)$/;
const COLOR = /#[0-9a-fA-F]{3,8}\b|(?:rgba?|hsla?)\([^()]*\)|color-mix\((?:[^()]|\([^()]*\))*\)/g;
const IGNORED = /^(0|none|inherit|50%|auto|initial|unset)$/;

/** value → uses ({ file, line }) */
const uses = new Map();
/** Counts a use of `value` under `key` (the value, or `property: value` for whole values). */
const add = (key, value, file, line) => {
    if (IGNORED.test(value) || /^(var\([^)]*\)\s*)+$/.test(value)) return;
    if (!uses.has(key)) uses.set(key, []);
    uses.get(key).push({ file, line });
};

for (const file of files) {
    // Declarations, multi-line values joined: `name: value;` with comments removed. A declaration whose line ends
    // with a comment says why its value stands alone (another purpose, a `::backdrop`) and is not counted.
    const original = readFileSync(join(repo, file), 'utf8');
    const lines = original.split('\n');
    const text = original.replace(/\/\*[\s\S]*?\*\//g, m => m.replace(/[^\n]/g, ' '));
    for (const m of text.matchAll(/(^|[;{])\s*([a-z-]+)\s*:\s*([^;{}]+);/gm)) {
        const [, , property, raw] = m;
        if (property.startsWith('--')) continue;
        const value = raw.replace(/\s+/g, ' ').trim();
        const line = text.slice(0, m.index + m[0].indexOf(property)).split('\n').length;
        const end = text.slice(0, m.index + m[0].length).split('\n').length;
        if (/\*\/$/.test(lines[end - 1].trimEnd())) continue;
        // A z-index under 10 orders siblings within one component: not a layer of the page.
        if (property === 'z-index' && Number(value) < 10) continue;
        if (WHOLE.test(property)) {
            if (!value.includes('var(')) add(`${property}: ${value}`, value, file, line);
        } else {
            // A color repeated inside one value (a gradient's stops) is one use.
            for (const color of new Set(value.match(COLOR) ?? [])) add(color, color, file, line);
        }
    }
}

const repeated = [...uses].filter(([, list]) => list.length >= 2).sort((a, b) => b[1].length - a[1].length);
for (const [value, list] of repeated) {
    console.log(`${String(list.length).padStart(4)}  ${value}`);
    if (where) for (const u of list) console.log(`        ${u.file}:${u.line}`);
}
console.log(`${repeated.length} values repeated`);

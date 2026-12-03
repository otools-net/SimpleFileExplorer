#!/usr/bin/env node
// Splits a global stylesheet of src/Sfe.Web/src/styles/ into a folder of parts, cut at the lines given, in order:
// the file then only imports its parts, so the rules keep their order and the built client stays the same
// (check it with `references.mjs --only client`). A part starting with a `/* ---------- Title ---------- */` banner
// gets `/* Title. */` instead. Every line of the file goes into exactly one part, unchanged otherwise.
//
//   node agents/tools/readability/split-css.mjs <file.css> --head "<what the parts are>" <line>:<name> ...
//
// The first cut must be line 1; each <name> is a file name without `.css`, written in a folder named after the
// file (`styles/access.css` -> `styles/access/<name>.css`). Line endings are kept.
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { basename, dirname, join } from 'node:path';

const args = process.argv.slice(2);
const headAt = args.indexOf('--head');
if (args.length < 4 || headAt < 0 || !args[headAt + 1]) {
    console.error('usage: split-css.mjs <file.css> --head "<text>" <line>:<name> ...');
    process.exit(2);
}
const head = args[headAt + 1];
const rest = args.filter((_, i) => i !== headAt && i !== headAt + 1);
const [file, ...cutArgs] = rest;

const text = readFileSync(file, 'utf8');
const eol = text.includes('\r\n') ? '\r\n' : '\n';
const lines = text.split(eol);
if (lines.at(-1) === '') lines.pop();

const cuts = cutArgs.map((arg) => {
    const [line, name] = arg.split(':');
    return { line: Number(line), name };
});
if (cuts[0].line !== 1) throw new Error('the first cut must be line 1');
cuts.forEach((cut, i) => {
    if (!Number.isInteger(cut.line) || cut.line < 1 || cut.line > lines.length || !cut.name)
        throw new Error(`bad cut: ${cutArgs[i]}`);
    if (i > 0 && cut.line <= cuts[i - 1].line) throw new Error(`cuts out of order at ${cutArgs[i]}`);
    if (cuts.findIndex((c) => c.name === cut.name) !== i) throw new Error(`name used twice: ${cut.name}`);
});

const folderName = basename(file, '.css');
const folder = join(dirname(file), folderName);
mkdirSync(folder, { recursive: true });

const banner = /^\/\* -{3,} (.*?) ?-* ?\*\/$/;
const parts = [];
cuts.forEach((cut, i) => {
    const end = i + 1 < cuts.length ? cuts[i + 1].line - 1 : lines.length;
    const part = lines.slice(cut.line - 1, end);
    parts.push(...part);
    const titled = banner.exec(part[0]);
    if (titled) part[0] = `/* ${titled[1].replace(/[.:]?$/, '.')} */`;
    while (part.length && part.at(-1).trim() === '') part.pop();
    if (!part.length) throw new Error(`empty part: ${cut.name}`);
    writeFileSync(join(folder, `${cut.name}.css`), part.join(eol) + eol);
    console.log(`${folderName}/${cut.name}.css  ${part.length} lines`);
});
if (parts.join(eol) !== lines.join(eol)) throw new Error('the parts do not add up to the file');

const wrapped = wrap(head, 116).map((line) => ` * ${line}`.trimEnd());
const imports = cuts.map((cut) => `@import './${folderName}/${cut.name}.css';`);
writeFileSync(file, ['/*', ...wrapped, ' */', ...imports, ''].join(eol));
console.log(`${basename(file)} imports ${cuts.length} parts`);

function wrap(words, width) {
    const out = [''];
    for (const word of words.split(/\s+/)) {
        const last = out.at(-1);
        if (last && last.length + 1 + word.length > width) out.push(word);
        else out[out.length - 1] = last ? `${last} ${word}` : word;
    }
    return out;
}

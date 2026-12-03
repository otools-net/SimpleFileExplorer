#!/usr/bin/env node
// Brings Markdown lines back within 120 characters after a rename made them longer (rename-in-notes.py): the words
// past the limit move to the start of the paragraph's next line, which may in turn pass its overflow on. A line
// ending its paragraph (next line blank, a bullet, a heading, a table, a fence) gets a new continuation line,
// indented as the line's text is. Tables, headings and fenced code are left alone; a word longer than the room
// (a long path) stays where it is. README.md says how.
//
//   node agents/tools/readability/rewrap-notes.mjs <file.md>... [--check]
import { readFileSync, writeFileSync } from 'node:fs';

const LIMIT = 120;
const args = process.argv.slice(2);
const check = args.includes('--check');
const files = args.filter((a) => a !== '--check');
let left = 0;

for (const file of files) {
    const text = readFileSync(file, 'utf8');
    const eol = text.includes('\r\n') ? '\r\n' : '\n';
    const lines = text.split(/\r?\n/);
    let fenced = fencedLines(lines);
    const longBefore = lines.filter((l, i) => l.length > LIMIT && !fenced.has(i) && isProse(l)).length;
    let changed = 0;
    for (let i = 0; i < lines.length; i++) {
        if (lines[i].length <= LIMIT || fenced.has(i) || !isProse(lines[i])) continue;
        const split = splitAt(lines[i]);
        if (!split) continue;
        const [head, tail] = split;
        lines[i] = head;
        if (continues(lines, i + 1, fenced)) lines[i + 1] = `${indentOf(lines[i + 1])}${tail} ${lines[i + 1].trim()}`;
        else {
            lines.splice(i + 1, 0, `${continuationIndent(head)}${tail}`);
            fenced = fencedLines(lines); // the lines below moved down by one
        }
        changed++;
    }
    if (check) {
        left += longBefore;
        if (longBefore > 0) console.log(`${file}: ${longBefore} lines over ${LIMIT}`);
        continue;
    }
    const long = lines.filter((l, i) => l.length > LIMIT && !fenced.has(i) && isProse(l)).length;
    if (changed > 0) writeFileSync(file, lines.join(eol));
    if (changed > 0 || long > 0) console.log(`${file}: ${changed} rewrapped${long > 0 ? `, ${long} still long` : ''}`);
}
process.exit(check && left > 0 ? 1 : 0);

/** The line cut at the last space that leaves it within the limit, past its indentation and bullet. */
function splitAt(line) {
    const start = continuationIndent(line).length;
    const cut = line.lastIndexOf(' ', LIMIT);
    if (cut <= start) return null;
    return [line.slice(0, cut).trimEnd(), line.slice(cut + 1).trim()];
}

/** Whether the next line carries on the same paragraph (indented text, not a new bullet or block). */
function continues(lines, i, fenced) {
    const next = lines[i];
    if (next === undefined || next.trim() === '' || fenced.has(i) || !isProse(next)) return false;
    return !/^\s*([-*+]|\d+\.)\s/.test(next);
}

function isProse(line) {
    return !/^\s*(#|\||```|<!--)/.test(line);
}

function indentOf(line) {
    return /^\s*/.exec(line)[0];
}

/** The indentation the text of a line starts at: past a bullet or a number. */
function continuationIndent(line) {
    const m = /^(\s*)(?:([-*+]|\d+\.)\s+)?/.exec(line);
    return ' '.repeat(m[0].length);
}

function fencedLines(lines) {
    const inside = new Set();
    let open = false;
    lines.forEach((line, i) => {
        if (/^\s*```/.test(line)) {
            inside.add(i);
            open = !open;
        } else if (open) inside.add(i);
    });
    return inside;
}

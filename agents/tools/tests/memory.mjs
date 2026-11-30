#!/usr/bin/env node
// Sums up the memory log of a dotnet test run (SFE_TEST_MEMORY_LOG, tests/Sfe.Tests/Infrastructure/MemoryProbe.cs):
// the classes after whose tests the managed heap grew most, and the test servers still alive. Tests run in parallel,
// so a class is charged with the growth seen after its tests: look at the top of the list, not its exact numbers.
//
//   node agents/tools/tests/memory.mjs <log> [count]
import fs from 'node:fs';

const [file, count = '15'] = process.argv.slice(2);
if (!file) {
    console.error('usage: memory.mjs <log written through SFE_TEST_MEMORY_LOG> [classes shown]');
    process.exit(2);
}
const lines = fs
    .readFileSync(file, 'utf8')
    .split('\n')
    .filter(Boolean)
    .map(line => {
        const [time, test, heap, workingSet, servers] = line.split('\t');
        return { time, test, heap: Number(heap), workingSet: Number(workingSet), servers: Number(servers) };
    });
if (lines.length === 0) {
    console.log('empty log');
    process.exit(0);
}

const classes = new Map();
let before = lines[0].heap;
for (const line of lines) {
    const name = line.test.replace(/\.[^.]+$/, '').replace(/^.*\./, '');
    const entry = classes.get(name) ?? { name, tests: 0, growth: 0, servers: 0 };
    entry.tests++;
    entry.growth += line.heap - before;
    entry.servers = Math.max(entry.servers, line.servers);
    classes.set(name, entry);
    before = line.heap;
}

const last = lines.at(-1);
const peak = lines.reduce((top, line) => (line.workingSet > top.workingSet ? line : top));
console.log(`${lines.length} tests, ${lines[0].time} to ${last.time}`);
console.log(`managed heap: ${lines[0].heap} MB after the first test, ${last.heap} MB after the last`);
console.log(`working set: peak ${peak.workingSet} MB (after ${peak.test}), ${last.workingSet} MB at the end`);
console.log(`test servers alive at the end: ${last.servers}`);
console.log(`\nheap growth after each class's tests (MB), most first:`);
for (const entry of [...classes.values()].sort((a, b) => b.growth - a.growth).slice(0, Number(count)))
    console.log(`  ${String(entry.growth).padStart(6)}  ${entry.name} (${entry.tests} tests, servers alive up to ${entry.servers})`);

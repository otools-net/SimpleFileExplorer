// Before moving a style partial out of styles.css into a bundle linked on its own (lazy-styles.ts): the rules of the
// partials whose order against it changes, that name one of its classes. Linked after the page's styles (`last`), it
// now wins over the partials that came after it at equal specificity; linked before them (`first`), it loses to the
// partials that came before it. Each line is a rule to look at; generic classes (button, active…) are listed apart.
// Usage (from the repo root): node agents/tools/bundle-size/css-overlap.mjs <partial> [first|last] [--was-before tags]
// `--was-before` names the partial that followed it in styles.css (default: read from styles.css itself).
import fs from 'node:fs';
import path from 'node:path';

const root = 'src/Sfe.Web/src';
const [name, ...rest] = process.argv.slice(2);
if (!name) {
    console.error('Usage: node css-overlap.mjs <partial> [--was-before <partial>]');
    process.exit(1);
}
const GENERIC = new Set(
    'button icon-button primary active ghost link-button open selected icon field page warning current'.split(' '),
);

// A partial and its folder (`reader.css` + `reader/*.css`).
const sources = (partial) => {
    const dir = path.join(root, 'styles', partial);
    const own = path.join(root, 'styles', `${partial}.css`);
    const parts = fs.existsSync(dir) ? fs.readdirSync(dir).map((f) => path.join(dir, f)) : [];
    return [own, ...parts].filter((f) => fs.existsSync(f) && f.endsWith('.css'));
};
const classesOf = (files) =>
    new Set(files.flatMap((f) => [...fs.readFileSync(f, 'utf8').matchAll(/\.([a-z][a-z0-9-]*)/g)].map((m) => m[1])));

const order = [...fs.readFileSync(path.join(root, 'styles.css'), 'utf8').matchAll(/styles\/([a-z-]+)\.css/g)].map(
    (m) => m[1],
);
const next = rest.includes('--was-before') ? rest[rest.indexOf('--was-before') + 1] : order[order.indexOf(name) + 1];
const placed = rest.includes('first') ? 'first' : 'last';
const crossed =
    placed === 'last'
        ? order.slice(order.indexOf(next)).filter((p) => p !== name)
        : order.slice(0, order.indexOf(next)).filter((p) => p !== name);
const own = classesOf(sources(name));
const generic = new Set();
for (const partial of crossed)
    for (const file of sources(partial))
        fs.readFileSync(file, 'utf8')
            .split('\n')
            .forEach((line, i) => {
                const hits = [...line.matchAll(/\.([a-z][a-z0-9-]*)/g)].map((m) => m[1]).filter((c) => own.has(c));
                if (!hits.length || !/[{,]\s*$/.test(line)) return;
                if (hits.every((c) => GENERIC.has(c))) hits.forEach((c) => generic.add(c));
                else console.log(`${file.split(path.sep).join('/')}:${i + 1}  ${line.trim()}`);
            });
console.log(`(generic classes also used later: ${[...generic].join(', ') || 'none'})`);

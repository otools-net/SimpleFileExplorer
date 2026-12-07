import { readFileSync, writeFileSync } from 'node:fs';
import { keyGroups } from './key-sheet-rows';
import { SheetArea } from './sheet-areas';

/*
 * The tables of docs/user-guide/keyboard.md are made from the key registries, as the sheet is. A key added, changed
 * or described differently fails this test: write the tables again with
 * `SFE_KEYS_DOCS=write npm test -- --include src/app/keys/sheet/keyboard-docs.spec.ts` (Git Bash).
 */

const PAGE = '../../docs/user-guide/keyboard.md';
const AREAS: SheetArea[] = [
    'global',
    'listing',
    'timeline',
    'tree',
    'viewer',
    'slideshow',
    'video',
    'audio',
    'mini',
    'text',
    'editor',
];

/** The table of an area, as the page has it between `<!-- keys: area -->` and `<!-- /keys -->`. */
function table(area: SheetArea): string {
    const [group] = keyGroups([area], false);
    const rows = group.rows.map((row) => `| ${row.keys.join(' or ')} | ${row.label} |`);
    return ['| Keys | What they do |', '|---|---|', ...rows].join('\n');
}

function withTables(page: string): string {
    return AREAS.reduce(
        (text, area) =>
            text.replace(
                new RegExp(`(<!-- keys: ${area} -->\n)[^]*?(<!-- /keys -->)`),
                (_, start: string, end: string) => `${start}${table(area)}\n${end}`,
            ),
        page,
    );
}

const readPage = (): string => readFileSync(PAGE, 'utf8').replaceAll('\r\n', '\n');

describe('the Keyboard page of the user docs', () => {
    it('lists the keys of every area as the registries declare them', () => {
        if (process.env['SFE_KEYS_DOCS'] === 'write') writeFileSync(PAGE, withTables(readPage()));
        const page = readPage();

        for (const area of AREAS)
            expect(page, `the ${area} keys`).toContain(`<!-- keys: ${area} -->\n${table(area)}\n`);
    });
});

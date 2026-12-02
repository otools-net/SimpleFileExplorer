// Lists what the client's classes miss of agents/docs/development/readability.md, "TypeScript and Angular":
// `readonly` on properties set once, `protected` for what only the template uses, `private` for what nothing outside
// the class uses, and the order of a class's members. See README.md.
//
//   node agents/tools/readability/ts-members.mjs                     # count per folder and check
//   node agents/tools/readability/ts-members.mjs --folder app/files  # file:line, member and finding
//   node agents/tools/readability/ts-members.mjs --fix [--folder f]  # writes `readonly`, `protected`, `private`
//   node agents/tools/readability/ts-members.mjs --fix-order [--folder f]  # sorts members by the rule's groups
//   … --fix-order --lazy-this --folder <file>  # a helper given `this` reads it later only (checked by hand)
//
// Uses are found with the TypeScript language service over the client and its specs (a member a spec uses stays
// public) and, for a component or directive, by name in its template and `host` bindings. The build checks the rest:
// a member another component's template reaches through a template reference fails `ng build` once made private.
// Inputs, outputs, members of an implemented interface or base class, and Angular's lifecycle hooks are left alone.

import { execFileSync } from 'node:child_process';
import { existsSync, readFileSync, writeFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const repo = resolve(dirname(fileURLToPath(import.meta.url)), '../../..');
const web = join(repo, 'src/Sfe.Web');
const clientRoot = 'src/Sfe.Web/src/';
const ts = createRequire(join(web, 'package.json'))('typescript');

const args = process.argv.slice(2);
const folderIndex = args.indexOf('--folder');
const folder = folderIndex >= 0 ? args[folderIndex + 1].replace(/\/$/, '') : null;
const fix = args.includes('--fix');
const fixOrder = args.includes('--fix-order');
const lazyThis = args.includes('--lazy-this');

const allFiles = execFileSync('git', ['ls-files', '--', `${clientRoot}*.ts`], { cwd: repo, encoding: 'utf8' })
    .split('\n')
    .filter(f => f && !f.endsWith('.d.ts'))
    .map(f => join(repo, f).replaceAll('\\', '/'));
const isChecked = f => !f.endsWith('.spec.ts') && !f.includes('/testing/') && !f.endsWith('/theme-boot.ts');
const relative = f => f.slice(join(repo, clientRoot).replaceAll('\\', '/').length);
const inFolder = f => folder === null || folder === '.' || relative(f) === folder || relative(f).startsWith(`${folder}/`);

const texts = new Map();
const host = {
    getScriptFileNames: () => allFiles,
    getScriptVersion: () => '1',
    getScriptSnapshot: f => {
        if (!existsSync(f)) return undefined;
        if (!texts.has(f)) texts.set(f, readFileSync(f, 'utf8'));
        return ts.ScriptSnapshot.fromString(texts.get(f));
    },
    getCurrentDirectory: () => web,
    getCompilationSettings: () => ({
        strict: true,
        target: ts.ScriptTarget.ES2022,
        module: ts.ModuleKind.Preserve,
        moduleResolution: ts.ModuleResolutionKind.Bundler,
        experimentalDecorators: true,
        skipLibCheck: true,
        types: ['vitest/globals', '@angular/localize'],
    }),
    getDefaultLibFileName: o => ts.getDefaultLibFilePath(o),
    fileExists: ts.sys.fileExists,
    readFile: ts.sys.readFile,
    readDirectory: ts.sys.readDirectory,
    directoryExists: ts.sys.directoryExists,
    getDirectories: ts.sys.getDirectories,
};
const service = ts.createLanguageService(host, ts.createDocumentRegistry());
const program = service.getProgram();

const ANGULAR_FIELDS = new Set([
    'input',
    'output',
    'model',
    'viewChild',
    'viewChildren',
    'contentChild',
    'contentChildren',
    'outputFromObservable',
]);
const ANGULAR_DECORATORS = new Set(['Input', 'Output', 'ViewChild', 'ViewChildren', 'ContentChild', 'ContentChildren']);
const HOST_DECORATORS = new Set(['HostListener', 'HostBinding']);
const LIFECYCLE = /^(ngOnChanges|ngOnInit|ngDoCheck|ngAfterContentInit|ngAfterContentChecked|ngAfterViewInit|ngAfterViewChecked|ngOnDestroy)$/;

/** Every component's and directive's expressions, filled by a first pass over all files. */
const allTemplates = [];
/** Whether another class's template reaches a member through an object (`drops.drop($event)`). */
const otherTemplateUses = (name, cls) => {
    const dotted = new RegExp(`\\.${name.replace(/\$/g, '\\$')}(?![\\w$])`);
    return allTemplates.some(t => t.cls !== cls && dotted.test(t.text));
};

const modifiersOf = node => ts.getModifiers?.(node) ?? [];
const decoratorsOf = node => (ts.canHaveDecorators(node) ? (ts.getDecorators(node) ?? []) : []);
const has = (node, kind) => modifiersOf(node).some(m => m.kind === kind);
const accessOf = node =>
    has(node, ts.SyntaxKind.PrivateKeyword)
        ? 'private'
        : has(node, ts.SyntaxKind.ProtectedKeyword)
          ? 'protected'
          : 'public';

/** The callee of an initializer: `inject(…)` → inject, `input.required(…)` → input, `x.asReadonly()` → null. */
function calleeOf(init) {
    if (!init || !ts.isCallExpression(init)) return null;
    let e = init.expression;
    if (ts.isPropertyAccessExpression(e) && ts.isIdentifier(e.expression)) e = e.expression;
    return ts.isIdentifier(e) ? e.text : null;
}

/**
 * The binding expressions of a template (interpolations, bound attributes, control-flow blocks), so that words of its
 * text ("Open", "close") are not taken for members.
 */
function expressionsOf(template) {
    const parts = [];
    for (const m of template.matchAll(/\{\{([\s\S]*?)\}\}/g)) parts.push(m[1]);
    for (const m of template.matchAll(/[[(*][^\s=]*\s*=\s*"([^"]*)"/g)) parts.push(m[1]);
    for (const m of template.matchAll(/[[(*][^\s=]*\s*=\s*'([^']*)'/g)) parts.push(m[1]);
    for (const m of template.matchAll(/@(?:if|else if|for|switch|case|let|defer)\b([^{]*)/g)) parts.push(m[1]);
    return parts.join('\n');
}

/** The template and host bindings of a component or directive, as one text to search names in. */
const angularTexts = new Map();
function angularTextOf(cls, file) {
    if (!angularTexts.has(cls)) angularTexts.set(cls, readAngularText(cls, file));
    return angularTexts.get(cls);
}
function readAngularText(cls, file) {
    let text = '';
    for (const decorator of decoratorsOf(cls)) {
        const call = decorator.expression;
        if (!ts.isCallExpression(call) || !ts.isIdentifier(call.expression)) continue;
        if (!['Component', 'Directive'].includes(call.expression.text)) continue;
        const options = call.arguments[0];
        if (!options || !ts.isObjectLiteralExpression(options)) continue;
        for (const p of options.properties) {
            if (!ts.isPropertyAssignment(p) || !ts.isIdentifier(p.name)) continue;
            if (p.name.text === 'templateUrl' && ts.isStringLiteralLike(p.initializer)) {
                text += expressionsOf(readFileSync(join(dirname(file), p.initializer.text), 'utf8'));
            } else if (p.name.text === 'template') {
                text += expressionsOf(p.initializer.getText());
            } else if (p.name.text === 'host') {
                text += p.initializer.getText();
            }
        }
        allTemplates.push({ cls, text });
        return { text };
    }
    return null;
}

/** The names a class must keep public: members of what it implements or extends. */
function inheritedNames(cls) {
    const checker = program.getTypeChecker();
    const names = new Set();
    for (const clause of cls.heritageClauses ?? []) {
        for (const t of clause.types) {
            const type = checker.getTypeAtLocation(t);
            for (const p of type.getProperties()) names.add(p.name);
        }
    }
    return names;
}

const word = name => new RegExp(`(?<![\\w$.])${name.replace(/\$/g, '\\$')}(?![\\w$])`);
const templateWrites = name =>
    new RegExp(
        `(?<![\\w$.])${name.replace(/\$/g, '\\$')}\\s*(?:[-+*/]?=(?!=)|\\+\\+|--)|\\[\\([\\w.-]+\\)\\]="\\s*${name}\\s*"`,
    );

/** Whether a position is in the constructor's own statements, not in a function they define (an effect, a timer). */
function inConstructorBody(ctor, at) {
    if (at < ctor.getStart() || at >= ctor.end) return false;
    let node = ctor;
    for (;;) {
        const child = node.getChildren().find(c => at >= c.getStart() && at < c.end);
        if (!child) return true;
        if (ts.isFunctionLike(child) || ts.isClassLike(child)) return false;
        node = child;
    }
}

/** Where each reference of a member is: inside its class (in the constructor or not) or outside it. */
function usesOf(member, cls, file) {
    const refs = service.findReferences(file, member.name.getStart()) ?? [];
    const uses = { outside: false, writes: false };
    const ctor = cls.members.find(ts.isConstructorDeclaration);
    for (const symbol of refs) {
        for (const ref of symbol.references) {
            const f = ref.fileName.replaceAll('\\', '/');
            const at = ref.textSpan.start;
            if (f === file && at === member.name.getStart()) continue;
            const inside = f === file && at >= cls.getStart() && at < cls.end;
            if (!inside) uses.outside = true;
            if (ref.isWriteAccess && !(inside && ctor && inConstructorBody(ctor, at))) uses.writes = true;
        }
    }
    return uses;
}

/** The group of a member in the rule's order (1 injected … 7 private methods). */
function groupOf(member) {
    const access = accessOf(member);
    if (ts.isPropertyDeclaration(member)) {
        const init = member.initializer;
        const callee = calleeOf(init);
        if (callee === 'inject') return 1;
        if (ANGULAR_FIELDS.has(callee) || decoratorsOf(member).some(d => ANGULAR_DECORATORS.has(nameOf(d)))) return 2;
        if (init && (ts.isArrowFunction(init) || ts.isFunctionExpression(init))) return access === 'private' ? 7 : 6;
        if (callee === 'computed') return 4;
        return 3;
    }
    if (ts.isConstructorDeclaration(member)) return 5;
    if (member.name && ts.isIdentifier(member.name) && LIFECYCLE.test(member.name.text)) return 5;
    if (ts.isMethodDeclaration(member) || ts.isGetAccessor(member) || ts.isSetAccessor(member)) {
        return access === 'private' ? 7 : 6;
    }
    return null;
}
const isInstanceProperty = m => ts.isPropertyDeclaration(m) && !has(m, ts.SyntaxKind.StaticKeyword);

/**
 * The group of each member; a property built from a later group's value (a helper made from a `computed`, an alias
 * of its signals) goes with that group.
 */
function groupsOf(cls) {
    const groups = new Map();
    const byName = new Map();
    for (const member of cls.members) {
        let group = groupOf(member);
        if (group !== null && isInstanceProperty(member)) {
            for (const read of eagerReadsOf(member.initializer, [])) {
                if (byName.has(read)) group = Math.max(group, byName.get(read));
            }
            if (ts.isIdentifier(member.name)) byName.set(member.name.text, group);
        }
        groups.set(member, group);
    }
    return groups;
}
const GROUPS = ['', 'injected', 'inputs/outputs/queries', 'state', 'computed', 'constructor/hooks', 'methods', 'private'];
const nameOf = d =>
    ts.isCallExpression(d.expression) && ts.isIdentifier(d.expression.expression)
        ? d.expression.expression.text
        : ts.isIdentifier(d.expression)
          ? d.expression.text
          : '';

function findingsOf(file) {
    const source = program.getSourceFile(file);
    const findings = [];
    const at = node => source.getLineAndCharacterOfPosition(node.getStart(source)).line + 1;
    const visit = node => {
        if (ts.isClassDeclaration(node) && node.name) classFindings(node);
        ts.forEachChild(node, visit);
    };
    const classFindings = cls => {
        const angular = angularTextOf(cls, file);
        const inherited = inheritedNames(cls);
        const isAbstract = has(cls, ts.SyntaxKind.AbstractKeyword);
        let highest = 0;
        let orderReported = false;
        const groups = groupsOf(cls);
        for (const member of cls.members) {
            const group = groups.get(member) ?? null;
            if (group !== null && group < highest && !orderReported) {
                const name = member.name?.getText(source) ?? 'constructor';
                findings.push({ file, line: at(member), name, kind: 'order', detail: `${GROUPS[group]} after ${GROUPS[highest]}`, cls: cls.name.text });
                orderReported = true;
            }
            if (group !== null) highest = Math.max(highest, group);

            if (!member.name || !ts.isIdentifier(member.name)) continue;
            if (!(ts.isPropertyDeclaration(member) || ts.isMethodDeclaration(member) || ts.isGetAccessor(member) || ts.isSetAccessor(member))) continue;
            const name = member.name.text;
            if (has(member, ts.SyntaxKind.AbstractKeyword) || has(member, ts.SyntaxKind.OverrideKeyword)) continue;
            if (inherited.has(name) || LIFECYCLE.test(name)) continue;
            const decorators = decoratorsOf(member).map(nameOf);
            const callee = ts.isPropertyDeclaration(member) ? calleeOf(member.initializer) : null;
            const angularField = ANGULAR_FIELDS.has(callee) || decorators.some(d => ANGULAR_DECORATORS.has(d));
            const uses = usesOf(member, cls, file);
            const inTemplate = angular !== null && word(name).test(angular.text);
            const add = (kind, detail) => findings.push({ file, line: at(member), name, kind, detail, member, cls: cls.name.text });

            if (
                ts.isPropertyDeclaration(member) &&
                !has(member, ts.SyntaxKind.ReadonlyKeyword) &&
                !uses.writes &&
                !decorators.some(d => ANGULAR_DECORATORS.has(d)) &&
                !(angular && templateWrites(name).test(angular.text))
            ) {
                add('readonly', 'set once');
            }
            if (angularField || decorators.some(d => HOST_DECORATORS.has(d)) || uses.outside) continue;
            if (otherTemplateUses(name, cls)) continue;
            const access = accessOf(member);
            if (access === 'public' && inTemplate) add('protected', 'only the template uses it');
            else if (access === 'public' && !isAbstract) add('private', 'nothing outside the class uses it');
            else if (access === 'protected' && !inTemplate && angular !== null && !isAbstract) {
                add('private', 'protected, not in the template');
            }
        }
    };
    visit(source);
    return findings;
}

/**
 * What a property's initializer reads while the object is built: `this.x` outside any function it defines. A bare
 * `this` handed over (`new Helper(this)`) may read anything declared above it, so it depends on all of them.
 */
function eagerReadsOf(init, before) {
    const reads = new Set();
    const walk = node => {
        if (
            ts.isArrowFunction(node) ||
            ts.isFunctionExpression(node) ||
            ts.isFunctionDeclaration(node) ||
            ts.isMethodDeclaration(node) ||
            ts.isAccessor(node) ||
            ts.isClassExpression(node)
        ) {
            return;
        }
        if (node.kind === ts.SyntaxKind.ThisKeyword) {
            const parent = node.parent;
            if (ts.isPropertyAccessExpression(parent) && parent.expression === node) reads.add(parent.name.text);
            else if (!lazyThis) for (const name of before) reads.add(name);
        }
        ts.forEachChild(node, walk);
    };
    if (init) walk(init);
    return reads;
}

/**
 * The class's text with its members sorted by group, each keeping its comments and the order it had within its
 * group; null (with the reason) when a property would come before one its initializer reads.
 */
function reorderedClass(cls, source, text) {
    const members = [...cls.members];
    if (members.length < 2) return null;
    const chunks = [];
    let group = 0;
    const groups = groupsOf(cls);
    for (const member of members) {
        // A member's chunk starts after the line ending that follows the previous member (a trailing comment on that
        // line stays with it) and ends with its own line.
        const trivia = text.slice(member.getFullStart(), member.getStart(source));
        const newline = trivia.indexOf('\n');
        if (newline < 0) return { skipped: 'two members on one line' };
        const start = member.getFullStart() + newline + 1;
        const lineEnd = text.indexOf('\n', member.end);
        const rest = text.slice(member.end, lineEnd);
        if (!/^\s*(\/\/.*)?\r?$/.test(rest)) return { skipped: 'something after a member on its line' };
        group = groups.get(member) ?? group;
        chunks.push({ member, start, end: lineEnd, group });
    }
    const nameAt = c => (c.member.name && ts.isIdentifier(c.member.name) ? c.member.name.text : null);
    const properties = chunks.filter(c => isInstanceProperty(c.member));
    const sorted = chunks.map((c, i) => ({ ...c, i })).sort((a, b) => a.group - b.group || a.i - b.i);
    if (sorted.every((c, i) => c.i === i)) return null;

    const newIndex = new Map(sorted.map((c, i) => [nameAt(c), i]));
    for (const [k, c] of properties.entries()) {
        const before = properties.slice(0, k).map(nameAt).filter(Boolean);
        for (const read of eagerReadsOf(c.member.initializer, before)) {
            if (!properties.some(p => nameAt(p) === read)) continue;
            if (newIndex.get(read) > newIndex.get(nameAt(c))) {
                return { skipped: `${nameAt(c)} reads ${read} when built` };
            }
        }
    }
    const first = chunks[0].start;
    const last = chunks.at(-1).end;
    // One blank line between groups, none before the first member; within a group, the blank lines it had.
    const blank = /^\r?\n/;
    const body = sorted
        .map((c, i) => {
            const chunk = text.slice(c.start, c.end);
            if (i === 0) return chunk.replace(blank, '');
            const newGroup = c.group !== sorted[i - 1].group;
            return newGroup && !blank.test(chunk) ? (text.includes('\r\n') ? '\r\n' : '\n') + chunk : chunk;
        })
        .join('\n');
    return { start: first, end: last, text: body };
}

/** Sorts the members of every class of the given files; returns the classes left as they were, with why. */
function applyOrder(files) {
    const skipped = [];
    let changed = 0;
    for (const file of files) {
        const text = readFileSync(file, 'utf8');
        const source = ts.createSourceFile(file, text, ts.ScriptTarget.Latest, true);
        const edits = [];
        const visit = node => {
            if (ts.isClassDeclaration(node) && node.name) {
                const result = reorderedClass(node, source, text);
                if (result?.skipped) skipped.push(`${relative(file)}  ${node.name.text}: ${result.skipped}`);
                else if (result) edits.push(result);
            }
            ts.forEachChild(node, visit);
        };
        visit(source);
        if (edits.length === 0) continue;
        let out = text;
        for (const e of edits.sort((a, b) => b.start - a.start)) out = out.slice(0, e.start) + e.text + out.slice(e.end);
        writeFileSync(file, out);
        changed += edits.length;
    }
    return { changed, skipped };
}

/** Writes the modifiers of the findings into their files, last position first. */
function applyFixes(findings) {
    const perFile = Map.groupBy(findings.filter(f => f.kind !== 'order'), f => f.file);
    for (const [file, list] of perFile) {
        let text = readFileSync(file, 'utf8');
        const edits = [];
        for (const f of list) {
            const m = f.member;
            const access = modifiersOf(m).find(x =>
                [ts.SyntaxKind.PublicKeyword, ts.SyntaxKind.ProtectedKeyword, ts.SyntaxKind.PrivateKeyword].includes(x.kind),
            );
            if (f.kind === 'readonly') {
                // `readonly` goes after the access and `static` modifiers, before the name.
                const after = modifiersOf(m).filter(x => x.kind !== ts.SyntaxKind.Decorator).at(-1);
                const pos = after ? after.end : m.name.getStart();
                edits.push({ pos, end: pos, text: after ? ' readonly' : 'readonly ' });
            } else if (access) {
                edits.push({ pos: access.getStart(), end: access.end, text: f.kind });
            } else {
                const first = modifiersOf(m).find(x => x.kind !== ts.SyntaxKind.Decorator);
                const pos = first ? first.getStart() : m.name.getStart();
                edits.push({ pos, end: pos, text: `${f.kind} ` });
            }
        }
        edits.sort((a, b) => b.pos - a.pos || b.text.localeCompare(a.text));
        for (const e of edits) text = text.slice(0, e.pos) + e.text + text.slice(e.end);
        writeFileSync(file, text);
    }
}

// Every template first: a member another template reaches stays public.
for (const file of allFiles.filter(isChecked)) {
    const visit = node => {
        if (ts.isClassDeclaration(node) && node.name) angularTextOf(node, file);
        ts.forEachChild(node, visit);
    };
    visit(program.getSourceFile(file));
}
const findings = fixOrder ? [] : allFiles.filter(isChecked).filter(inFolder).flatMap(findingsOf);

if (fixOrder) {
    const { changed, skipped } = applyOrder(allFiles.filter(isChecked).filter(inFolder));
    for (const s of skipped) console.log(`left: ${s}`);
    console.log(`${changed} classes sorted, ${skipped.length} left`);
} else if (fix) {
    applyFixes(findings);
    const counts = Object.groupBy(findings.filter(f => f.kind !== 'order'), f => f.kind);
    console.log(Object.entries(counts).map(([k, v]) => `${k} ${v.length}`).join(', ') || 'nothing to fix');
} else if (folder !== null) {
    for (const f of findings) console.log(`${f.file.slice(repo.length + 1)}:${f.line}  ${f.cls}.${f.name}  ${f.kind}: ${f.detail}`);
    console.log(`${findings.length} findings`);
} else {
    const kinds = ['readonly', 'protected', 'private', 'order'];
    const perFolder = new Map();
    for (const f of findings) {
        const key = dirname(relative(f.file));
        const counts = perFolder.get(key) ?? Object.fromEntries(kinds.map(k => [k, 0]));
        counts[f.kind]++;
        perFolder.set(key, counts);
    }
    const sum = c => kinds.reduce((t, k) => t + c[k], 0);
    const pad = v => String(v).padStart(5);
    console.log(`${kinds.map(k => k.padStart(9)).join('')}  folder`);
    for (const [key, c] of [...perFolder].sort((a, b) => sum(b[1]) - sum(a[1]))) {
        console.log(`${kinds.map(k => pad(c[k]).padStart(9)).join('')}  ${key}`);
    }
    const total = Object.fromEntries(kinds.map(k => [k, findings.filter(f => f.kind === k).length]));
    console.log(`${kinds.map(k => pad(total[k]).padStart(9)).join('')}  total`);
}

# Readability measurements

Files: `measure.mjs` (the counts), `baseline.mjs` and `baseline.json` (the ratchet), `rewrap-comments.mjs` (long
comments), `references.mjs` (outputs a refactoring must leave unchanged). The rules they serve:
`agents/docs/development/readability.md`; the refactoring they were made for ended 2026-12-03 (its plan in git:
`git show c6f85742:agents/docs/development/readability-refactoring-plan.md`).

Counts what is over the size limits of `agents/docs/development/readability.md` ("Sizes") and lists it worst first:
the worklist of the refactoring, and how far it is. Reads the files git tracks, changes nothing. Node.js 22+ and the
client's packages (`npm ci` in `src/Sfe.Web`: TypeScript files are read with the compiler's parser).

```sh
# the summary table, then the 15 worst of each kind per area
node agents/tools/readability/measure.mjs

# one area (server, "server tests", client, "client tests", "e2e tests", styles, templates), more rows
node agents/tools/readability/measure.mjs --area client --top 40

# everything as JSON (every file, function, class and template measured)
node agents/tools/readability/measure.mjs --json > <tmp>/readability.json
```

| Measure | How |
|---|---|
| lines over 120 characters, files over 400 lines (tests: 800) | every area |
| functions over 60 lines, with more than 5 parameters, nested deeper than 3 | not in tests (a `describe` is an outline) |
| classes with more than 8 dependencies | C#: parameters of the primary constructor; TypeScript: `inject()` fields |
| inline templates over 40 lines | `template:` of a component |
| files declaring several top-level types (an `…Contracts.cs` or `…Models.cs` within the file limit is allowed) | C# |

- The limits are the `LIMITS` constant at the top of `measure.mjs`: change them there and in `readability.md` together.
- **C# is measured by its layout** (CSharpier's: Allman braces, 4 spaces, file-scoped namespaces), not parsed: a
  member is a `{` alone on its line at 4 or 8 spaces after a header with parentheses (past the `)` CSharpier puts on
  its own line), or an expression-bodied method (`Name(…) =>` at 4 or 8 spaces, up to the `;` that closes its
  brackets). Counts are close, not exact: a multi-line lambda assigned to a field and an expression-bodied property
  are not functions; "nested" counts the blocks open at once (statements, lambdas, local
  functions), not the braces of initializers. Run `dotnet csharpier format .` first if the layout is off.
  Migrations (`Data/*Migrations/`) and the generated client (`src/Sfe.Client/Generated/`) are left out.
- TypeScript is exact: nesting counts `if`/loops/`switch`/`try` inside one another, `else if` staying at its `if`'s
  level, inner functions measured on their own.
- C# formatting and style are not this tool's job: CSharpier and `dotnet format style`
  ([readability › Checking](../../docs/development/readability.md#checking)).

## Comments over the limit

```sh
node agents/tools/readability/rewrap-comments.mjs src tests        # rewrites them
node agents/tools/readability/rewrap-comments.mjs --check src      # exit 1 when some are left
```

- C# `///` and `//`, TypeScript `//` and the ` * ` lines of block comments, CSS block comments; a comment at the end of
  a code line is not touched.
- Only the paragraph holding a long line is reflowed, with its own prefix; a paragraph ends at a blank comment line,
  a tag line (`<param …>`, `</summary>`), a bullet, a JSDoc `@tag`. A one-line `<summary>…</summary>` too long takes
  the block form (tags on lines of their own). Words, `<tags …>` and `` `code` `` are never split, so a single
  `<see cref="…"/>` longer than the line stays long; `<code>` and fenced blocks are left alone.
- A second run changes nothing (checked on `src/`, 2026-11-12).

## The baseline (no file gets worse)

`baseline.json` holds what each file is over the limits by (its lines when over the file limit, its long lines, its
types when several, and how many of its functions, classes and templates are over a limit), one file per line. Code
in `baseline.mjs`.

```sh
# exit 1 when a file is worse than in baseline.json (a new file over a limit counts); says when some are better
node agents/tools/readability/measure.mjs --check
# rewrite it from the code, printing the totals before -> after
node agents/tools/readability/measure.mjs --write-baseline
```

- Run `--check` before each commit. A file worse than its baseline is brought back within it.
- A refactoring that **moves** debt (a type with long lines into its own file, a function into another class) fails
  the check for the new file: run `--write-baseline` and commit `baseline.json` with it; its diff shows where the debt
  went, and the totals printed must not grow.
- A commit that pays debt off runs `--write-baseline` too, so that the files it improved cannot slide back.
- Both measure every area (no `--area`); another path can follow the flag (`--check <file>`).

## References (what a refactoring must not change)

```sh
node agents/tools/readability/references.mjs <temp>/before            # on the commit before
node agents/tools/readability/references.mjs <temp>/after              # after the change
git diff --no-index <temp>/before <temp>/after                         # nothing, or only what was meant
node agents/tools/readability/references.mjs <temp>/x --only openapi,routes  # some (openapi, routes, ef, client)
```

| File | What | How |
|---|---|---|
| `openapi.json` | the OpenAPI document (routes, parameters, schemas, descriptions) | `OpenApiExportTests` with `SFE_OPENAPI_OUT`, through `dotnet test` (client build skipped) |
| `routes.txt` | every endpoint (the client's files left out): method, pattern, name, rights, folder scope, authorization policies, rate limit, its metadata types in order | `RouteExportTests` with `SFE_ROUTES_OUT`, through `dotnet test` |
| `ef-model.txt` | whether each EF context differs from its migrations' snapshot | `dotnet ef migrations has-pending-model-changes`: must say "No changes" |
| `client-build.txt` | the client build's files: content hash and size (chunk hashes left out of names and content), and the total | `ng build --output-path` into the folder (not `wwwroot`), the build then deleted |

- The folder must be outside the repository (the script refuses otherwise). About 2 minutes for all three.
- Two runs on the same code give identical files (checked 2026-11-12), so any difference is the change's.
- `client-build.txt` lists the hashed chunks as `chunk.js` with a hash of their content (the names of other chunks
  left out of it): a change that compiles to the same code gives the same file; any difference is a real one. A
  template moved to its `.html` file, or broken by `break-template-lines.mjs`, gives the same build (checked
  2026-11-13). Equal sizes alone are not enough: a text break once kept a `
` in the compiled template.

## Long strings (C#)

```sh
node agents/tools/readability/split-strings.mjs src/Sfe.Api src/Sfe.Core   # "a b" -> "a " + "b", then:
dotnet csharpier format src                                                 # lays out the + chains
node agents/tools/readability/rewrap-descriptions.mjs src/Sfe.Api          # OpenAPI descriptions in raw strings
```

- `split-strings.mjs` splits regular and interpolated literals at a space (after a punctuation mark when one is near
  the end), never inside a `{hole}` or an escape; both halves keep the prefix (`$`). It leaves verbatim (`@"`), raw
  and `u8` literals, a literal with a member access or index after it or a cast before it, patterns (`is`, `case`,
  switch arms), and interpolated strings near `SqlQuery`/`FromSql`/`ExecuteSql`: `$"a" + $"b"` is a `string`, not a
  `FormattableString` (EF's `SqlQuery` then does not compile; an API with both overloads would take the values into
  the SQL text). Build after it.
- `rewrap-descriptions.mjs` reflows the Markdown of raw strings given to `.WithDescription(` or assigned to a
  `…Description` name, only the paragraphs holding a long line; no line starts with `-`, `1.`, `#`, `>` or `|`. The
  OpenAPI document then differs only in where its descriptions break lines: compare it with whitespace collapsed.
- Raw strings that are SQL, test data or console text are not touched: by hand, or left with a comment saying why.

## Long strings (TypeScript)

```sh
node agents/tools/readability/split-strings-ts.mjs src/Sfe.Web/src tests/e2e   # splits, then Prettier, in turns
```

- Found with the compiler's syntax tree: `'…'`, `"…"` and the literal parts of templates (never inside `${…}`), split
  at a space between column 50 and the limit (after a punctuation mark when one is near), as `'a ' + 'b'`; Prettier
  lays out each file after a split, until no long line can take one.
- Left: imports, object keys, literal types, `as`/`satisfies`, tagged templates, a member access on the literal, enum
  members, strings inside a template's `${…}`, and Angular's inline `template:`/`styles:`.
- Check: the client build (`references.mjs --only client`) keeps every chunk's size, since esbuild folds `'a' + 'b'`
  back (checked 2026-11-12: identical after 242 splits).

## One type per file (C#)

```sh
dotnet run agents/tools/readability/split-types/SplitTypes.cs -- --dry-run src/Sfe.Core/Files   # what would move
dotnet run agents/tools/readability/split-types/SplitTypes.cs -- src/Sfe.Core/Files             # moves them
dotnet format style Sfe.slnx --severity warn --include src/Sfe.Core/Files/                        # unused usings
dotnet csharpier format src/Sfe.Core/Files
```

- A .NET 10 file-based app (`#:package Microsoft.CodeAnalysis.CSharp`): each top-level type is cut with Roslyn, its
  doc comment and attributes with it, into a file of the same folder and namespace; the file's usings are copied and
  `dotnet format style` drops those a new file does not need.
- Where a type goes: the type named like the file stays; the other types of `XEndpoints.cs` go to `XContracts.cs`;
  those of a class listed in `modelsOf` (`EditableSettings`) to `XModels.cs`; a `…Models.cs` or `…Contracts.cs`
  within 400 lines is left; anything else to `<Type>.cs`. A file none of whose types is named after it is deleted
  once they have left. An existing destination is refused (the file is left).
- Files that are not one file-scoped namespace (`Program.cs`) are left.
- Check: build, and `references.mjs --only openapi,ef` identical (schema names come from types, not files).

## The client's models by area

```sh
node agents/tools/readability/split-models.mjs            # prints where each declaration of core/models.ts goes
node agents/tools/readability/split-models.mjs --write    # writes the files; core/models.ts re-exports them
node agents/tools/readability/split-models.mjs --imports  # importers take each name from its file
```

- A declaration used (imported from `core/models`) by one area only goes to that area's models file
  (`tags/tag.models.ts`…); one used by several areas, or by `core/` itself, stays in `core/`, in a file by subject
  (`core/tag.models.ts`, `core/task.models.ts`…, the `CORE_FILES` table); what a core type refers to stays in core.
  `core/api.service.ts` does not count as a use (it carries every type).
- Each file imports what it refers to with `import type` (`import` for the guards that are functions);
  `core/models.ts` ends with `export *` of every new file, so no importer changes in that commit.
- `--imports` rewrites every `import { … } from '…/core/models'` into one import per file the names live in now
  (aliases and `type` kept); then the `export *` lines of `core/models.ts` can go.
- Check: both `tsc --noEmit` (app, spec), `npm test`, and the client build (`references.mjs --only client`): only
  `main.js` moved by a few bytes (two guard functions changed modules).

## Inline templates into .html files

```sh
node agents/tools/readability/move-templates.mjs --dry-run src/Sfe.Web/src/app   # what would move (over 40 lines)
node agents/tools/readability/move-templates.mjs src/Sfe.Web/src/app/access       # moves them
```

- `template: \`…\`` of a `@Component` becomes `templateUrl: './<file>.html'` (`<class>.component.html` when the file
  holds several components); the `.html` holds the string's value (escapes resolved), its common indentation
  removed unless it has `<pre>`, `<textarea>` or `ngPreserveWhitespaces`, and only down to 4 spaces where text meets
  a line that would start at column 0 (Angular keeps a lone newline in text, but collapses newline and spaces into
  one space). `${…}` templates are reported, not moved.
- Check: `npm test` and the client build (`references.mjs --only client`) identical file for file (checked
  2026-11-13 on the first 13).

## Long lines of templates

```sh
node agents/tools/readability/break-template-lines.mjs src/Sfe.Web/src/app          # breaks them
node agents/tools/readability/break-template-lines.mjs --check src/Sfe.Web/src/app  # exit 1 when some can be
```

- A long start tag gets one attribute per line, `>` at the start of the next line with the content right after it
  (`>Edit space</button>`): no whitespace enters the text. Long text is wrapped at a space outside tags, quoted values
  and `{{ }}`, the next line indented by two spaces or more: Angular collapses that run into one space (a lone `\n`
  would stay a newline).
- Inline templates too (`template: \`` ending its line, in `.ts` files): the same breaks inside the literal.
- A tag already over several lines, one of them long, is joined and broken the same way (not when a line break
  falls inside a quoted value: that would change the value).
- Left alone: control-flow lines (`@if (…) {`), attribute values longer than a line, and text in files with
  `<pre>`, `<textarea>` or `ngPreserveWhitespaces` (their tags are broken).
- Check: the client build identical (`references.mjs --only client`, content hashes).

## Route descriptions into fields

```sh
dotnet run agents/tools/readability/extract-descriptions/ExtractDescriptions.cs -- src/Sfe.Api/Endpoints/*Endpoints.cs
dotnet csharpier format src/Sfe.Api/Endpoints
```

- Each `.WithDescription(…)` of a `Map…` method whose argument spans lines (a raw string, or strings joined by `+`)
  becomes a field named after the route's `.WithName("X")`, `XDescription`, just before that method: `const` without
  holes, `static readonly` when interpolated. A raw string's lines move together, so its value is the same.
- Check: `references.mjs --only openapi,routes` identical.

## Route maps by group

```sh
dotnet run agents/tools/readability/split-route-maps/SplitRouteMaps.cs -- src/Sfe.Api/Endpoints/*Endpoints.cs
```

- A `Map…Endpoints` over 60 lines with two route groups or more (`var x = api.MapGroup("/path")…;`) is cut at each
  group, each part moved as it is into `Map<X>(RouteGroupBuilder api)`, called in the same order. Maps with fewer
  groups are reported: split them by subject by hand, each part taking its group as parameter.
- A route of an earlier group mapped after a later group's (`/file-tags/viewed` after the default tags) does not
  compile once cut: keep it last in a method of its own (`MapViewed(files)`), so the registration order stays.
- Check: `references.mjs --only openapi,routes` identical.

## Handler parameters into `[AsParameters]` records

`handler_params.py` (Python 3): `Source(path).rewrite(handler, new_parameters, first_lines)` replaces a handler's
parameter list and puts `var (…) = record;` lines first in its body; `deconstruct(handler, record, local_names)`
writes such a line with `_` for the names the body does not use; `services_record(…)` the text of a services record
file. A short script per endpoints file uses it (the pattern: [api-routes](../../docs/development/api-routes.md)).
Then CSharpier, `dotnet format style` (usings), a build, and `references.mjs --only openapi,routes`.

## Test files split by subject (C#, client specs)

`split-test-class/` (Python 3): one C# test class moved, member by member, into classes or partial files by
subject; one client spec moved, `describe` by `describe`, into specs by component; the checks that everything
arrived unchanged ([its README](split-test-class/README.md)).

## Stylesheets split by section

`split-css.mjs` cuts a global stylesheet of `src/Sfe.Web/src/styles/` into a folder of parts at the lines given, in
order, and leaves the file importing them (`styles/reader.css` -> `styles/reader/*.css`): the rules keep their order,
so the built client stays the same. A part starting with a `/* ---------- Title ---------- */` banner gets a plain
`/* Title. */`. It checks that the parts add up to the file.

```sh
node agents/tools/readability/split-css.mjs src/Sfe.Web/src/styles/access.css \
    --head "Spaces & accounts, my account, folder access: one file per page or part, in the order the rules cascade." \
    1:spaces 445:editors 631:my-account
node agents/tools/readability/references.mjs <tmp>/after --only client   # identical to the "before" one
```

Choose the cuts at comments that start a subject; only consecutive lines go together (moving a rule past another can
change which one wins).

## Doc comments (C#)

`doc-warnings.mjs` builds a project with its documentation file (into a temp folder: it can run beside a test run)
and lists the missing doc comments (CS1591) and incomplete `<param>` lists (CS1573): per folder, or each member of
one folder. `add-doc-comments.py` writes `<summary>` comments from a spec written by hand after reading the members:
`@ <file>`, then `<start of the member's line> => <comment>` per member; long comments are wrapped at 120, a blank
line is left between a commented member and its neighbours, line endings are kept. `<anchor> :: <name> => <text>`
adds a `<param>` to a member that has a comment (CS1573), and puts its `<param>` tags in the signature's order.
`=> <inheritdoc/>` writes that tag alone (overrides and interface members). `inherit-doc-spec.py` writes such a spec
from `doc-warnings.mjs --folder` output: the overrides, and the members named as a member of an interface their type
lists (extended interfaces and a few of .NET included); read it before applying it.
Positional records with many parameters read better written by hand (`<param>` for every one).

```sh
node agents/tools/readability/doc-warnings.mjs [--project src/Sfe.Api]          # count per folder, most first
node agents/tools/readability/doc-warnings.mjs --folder Data/Entities/Access     # file:line and member
node agents/tools/readability/doc-warnings.mjs --folder . --tree                 # every one of the project
python -X utf8 agents/tools/readability/add-doc-comments.py <tmp>/access.spec    # "not found" lines say what's left
python -X utf8 agents/tools/readability/inherit-doc-spec.py <tmp>/warnings.txt > <tmp>/inherit.spec
```

The build also shows crefs that don't resolve (CS1574): fix them with the folder.

## Exported functions of the client

`ts-exports.mjs` lists the client's exported functions (`export function`, `export const f = (…) =>`) that miss a
doc comment (`/** … */`, on the first signature of an overloaded one) or a stated return type (a constant with a
function type states it through its type). Specs and testing helpers are left out. Read-only.

```sh
node agents/tools/readability/ts-exports.mjs                     # count per folder: docs, return types
node agents/tools/readability/ts-exports.mjs --folder app/files  # file:line, name and what is missing
node agents/tools/readability/ts-exports.mjs --docs | --returns  # one check only
```

## Members of the client's classes

`ts-members.mjs` lists, for every class outside specs and testing helpers, the properties never written after the
constructor but not `readonly`, the public members only the class's own template (or `host` bindings) uses (→
`protected`), those nothing outside the class uses (→ `private`; a `protected` one its template doesn't use too), and
the classes whose members are out of the rule's order (injected, inputs/outputs/queries, state, `computed`,
constructor and hooks, methods, private methods; a property holding a function counts as a method).

```sh
node agents/tools/readability/ts-members.mjs                       # count per folder and finding (~30 s)
node agents/tools/readability/ts-members.mjs --folder app/files    # file:line, member and finding
node agents/tools/readability/ts-members.mjs --fix [--folder f]    # writes readonly, protected, private
node agents/tools/readability/ts-members.mjs --fix-order [--folder f]  # sorts the members of each class
```

- Uses come from the TypeScript language service over the client and its specs (a member a spec uses stays public),
  plus the binding expressions of every template (`{{ }}`, `[x]=`, `(x)=`, `@if (…)`): a member another template
  reaches as `.name` stays public. Inputs, outputs, queries, members of an implemented interface or a base class
  and lifecycle hooks are left alone. A write in a closure the constructor makes (an effect, a timer) counts as a
  write.
- After `--fix`: `ng build --configuration development --output-path <tmp>/x` (template access) and
  `npx tsc -p tsconfig.spec.json --noEmit` (specs) in `src/Sfe.Web`, then Prettier on the changed `.ts` files.
- `--fix-order` keeps each member's comments and its place within its group, puts a blank line between groups, and
  leaves a class alone (and says why) when a property would come before another its initializer reads while the
  object is built (`this.x` outside a function; a bare `this` handed to a helper counts as reading everything above
  it). A property built from a later group's value (a helper made from a `computed`, an alias of its signals) goes
  with that group. `--lazy-this --folder <file>` drops the bare-`this` rule for one file, once the helpers'
  constructors are read and only store their host. Blank lines between groups can push a file at 400 lines over:
  `measure.mjs --check` after.

## Repeated CSS values

`css-values.mjs` lists the design values the client's stylesheets repeat as literals: colours (`#hex`, `rgb()`,
`color-mix()`) inside any value, and whole `box-shadow`, `text-shadow`, `border-radius`, `z-index` (10 and over) and
`transition` values, each counted once per declaration. Custom property definitions, whole values using `var()`, and a
declaration whose line ends with a comment (why its value stands alone: another purpose, a `::backdrop`) are left
out. Read-only.

```sh
node agents/tools/readability/css-values.mjs           # values in 2 declarations or more
node agents/tools/readability/css-values.mjs --where   # with file:line of each
```

To name values, replace them at the listed lines only (a script reading `--where`): the same literal elsewhere (inside
another shadow) may mean something else. Then expand every new `var()` back to its definition and compare with
`HEAD` (the CSS must read the same), and keep `::backdrop` rules literal: older browsers give it no custom property.

## Async suffixes (C#)

`async-suffix.py` lists the methods returning `Task` or `ValueTask` whose name lacks `Async`, and renames them:
each declaration first, then each use the build names (unresolved names, members and crefs, by file, line and
column; the build writes the documentation file so that crefs are checked), round by round. A method whose class
already declares the new name is left alone and reported. Route names are given by `WithName`, so handlers renamed
keep the OpenAPI document and the routes identical (`references.mjs --only openapi,routes`).

```sh
python -X utf8 agents/tools/readability/async-suffix.py list src/Sfe.Api src/Sfe.Core src/Sfe.Client --skip Detached.Run
python -X utf8 agents/tools/readability/async-suffix.py rename src/Sfe.Api src/Sfe.Core src/Sfe.Client --skip Detached.Run
python -X utf8 agents/tools/readability/async-suffix.py uses src/Sfe.Api   # the uses only, after a round stopped
dotnet csharpier format src tests ; node agents/tools/readability/measure.mjs --check   # longer names wrap
```

## Files into a subfolder, namespace following (C#)

```sh
node agents/tools/readability/move-to-folder.mjs src/Sfe.Core/Settings/Levels \
  src/Sfe.Core/Settings/SettingLayers.cs src/Sfe.Core/Settings/SettingRows.cs --dry-run   # lists what it rewrites
node agents/tools/readability/move-to-folder.mjs src/Sfe.Core/Settings/Levels src/Sfe.Core/Settings/SettingLayers.cs …
dotnet build Sfe.slnx -p:SfeSkipWebClient=true
dotnet format style Sfe.slnx --diagnostics IDE0005 --severity warn   # the usings added for nothing
dotnet csharpier format <the files it listed>
```

- The files come from one folder, the target is a subfolder of it; their namespace gets the subfolder's names
  (`…Settings` -> `…Settings.Levels`). `git mv` keeps `git log --follow` and blame.
- A file that saw the moved types through the old namespace (its own, a child's, or a `using`) and names one, in
  code or in a comment, gets `using <new namespace>;`. Qualified names ending in a part of the old namespace
  (`Settings.SettingLayers`, `Core.Settings.SettingLayers`, the full name, also in strings) get the subfolder.
- A call to an extension method of a moved type (`api.MapFileEndpoints()`) names no type: such a call also makes a
  file that saw the old namespace get the `using`.
- A file without a namespace (`Program.cs`) sees the types only through its usings: it gets the new one when it had
  the old.
- Refuses a `partial` type whose other parts stay behind. Leaves `Migrations/`, `AccessMigrations/` and the
  generated client alone (EF snapshots name types in strings: history).
- Moved classes and records of `Sfe.Core` and `Sfe.Api` are added to `MovedLogCategories.cs` (old full name to new):
  `LegacyLogCategories` copies a user's `Logging` rule naming the old category to the new one;
  `LegacyLogCategoriesTests.EveryMovedClassExistsUnderItsNewName` checks the table.
- A qualified cref made longer can pass 120 characters (`measure.mjs --check` names it): wrap its comment.
- Crefs are not checked by the normal build: build once with `-p:GenerateDocumentationFile=true` and look for CS1574.
- `python -X utf8 agents/tools/readability/rename-in-notes.py` after `git add`: the notes naming a moved file get its
  new path (full, or without `src/Sfe.Core/`, with or without `.cs`; client files also from `src/app/`, `app/` or
  the app's folder, with or without `.ts`). Longer paths push lines past 120: then
  `node agents/tools/readability/rewrap-notes.mjs <the notes it changed>` (below). It also rewrites notes that tell
  history (a file as it was split): put those lines back by hand.
- Files already in the right folder but under their parent's namespace (IDE0130): `git mv` them up to the parent,
  then let the tool move them back down; the paths stay, the namespace and the `using`s follow.
- C# only; client files go with `move-ts-to-folder.mjs` (below).

## Client files into a subfolder

```sh
A=src/Sfe.Web/src/app/core
node agents/tools/readability/move-ts-to-folder.mjs $A/feedback $A/toast.service $A/notifications --dry-run
node agents/tools/readability/move-ts-to-folder.mjs $A/feedback $A/toast.service $A/notifications
git status --short src/Sfe.Web | awk '{print $NF}' | sed 's|^src/Sfe.Web/||' | grep -E '\.ts$' \
  | (cd src/Sfe.Web && xargs -n 60 npx prettier --write --log-level warn)   # the command line is too long for one
node agents/tools/i18n/extract.mjs                                          # messages.xlf names source files
```

- Prettier on the `.ts` files only: the templates aren't formatted by Prettier here, and it changes the whitespace
  of their `i18n` texts (a new translation id).
- An item is a path without extension (or one of its files): its `.ts`, `.spec.ts`, `.html` and `.css` move together
  (`git mv`).
- Every `./`/`../` string literal of every `.ts` (and `.css`) under `src/Sfe.Web/src` that names a file is resolved
  against the old places and written again from the new ones: imports, `export … from`, lazy `import()`s of the
  routes, `vi.mock`, `templateUrl`, `styleUrl`. A literal naming no file (`'./?path=Docs'`) stays.
- Checks: `npm run build`, `npm test`, `references.mjs --only client` identical (`3rdpartylicenses.txt` may change
  order, same size), `extract.mjs`: the same unit ids and sources, only reordered and new locations.

## Notes over 120 characters

```sh
node agents/tools/readability/rewrap-notes.mjs agents/docs/features/mail.md …   # rewrites them
node agents/tools/readability/rewrap-notes.mjs --check <files>                   # exit 1 when some are left
```

- For Markdown lines a rename made longer: the words past 120 characters move to the start of the paragraph's next
  line, which passes its own overflow on. A paragraph's last line gets a new continuation line at its text's indent.
- Tables, headings, HTML comments and fenced code are left alone; a line is cut only at a space, so one long path
  stays long. A code span may end up across two lines (Markdown shows it as one).

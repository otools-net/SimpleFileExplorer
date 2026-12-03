# Readability refactoring: handover

Files: [readability-refactoring-plan](readability-refactoring-plan.md) (the checklist and each phase's traps),
[readability](readability.md) (the rules), `agents/tools/readability/` (the tools, their
[README](../../tools/readability/README.md)). For the next session that continues the plan; delete it with the plan
(phase 8).

## Where it stands (2026-12-03, last session, `edge` at the end of the session)

| Phase | State |
|---|---|
| 0–4 | done |
| 5 Functions | done: none over 60 lines or nested over 3; 3 constructors with more than 5 parameters kept on purpose (`TrickplayService` 8, `ListingIndexer` 6, `ThumbnailService` 6); `measure.mjs` counts expression-bodied methods since this session |
| 6 Classes | done: no class over 8 dependencies or file over 400 lines (server, client, styles); no optional service left in a constructor but `WebDavStorage`'s previews (a provider's capability) |
| 7 Rules no tool measures | `catch (Exception)` reviewed in every server folder (a list of catches to narrow or log is in the plan: fix commits with tests); doc comments: none missing in Sfe.Core, Sfe.Api, Sfe.Client (CS1591 + CS1573 0, `doc-warnings.mjs`) nor on the client's exported functions (`ts-exports.mjs`); client: no `any`, every exported function states its return type, `)!` assertions 127 -> 27 (each with its reason); no section banner left anywhere; every server method returning a task ends in `Async` (`async-suffix.py`); client members `readonly`/`protected`/`private` and in order (`ts-members.mjs` 0); repeated CSS values named (`css-values.mjs` 0); open: the catches to narrow or log (fix commits) |
| 8 Checks | `npm run lint` (ESLint) clean and its rules errors; `dotnet build` shows the code style and code metrics at 0 warnings; CI runs every check (`checks.yml`); next: the plan's last item |
| 9 Folders and namespaces | done: every folder of about 20 items or more grouped by subject (server, tests, client `app/core` and `app/files`), namespaces follow folders and IDE0130 is a warning (but `Sfe.Client` and `Data/Entities`); tools `move-to-folder.mjs` (C#), `move-ts-to-folder.mjs` (client) |

`measure.mjs` totals: server 1 long line (a `cref` with an overload signature in `SettingsService.cs:176`, can't
wrap: an allowed exception), server tests 5 long lines, 3 many-parameter constructors; everything else 0.

## Session of 2026-12-03 (third, one session, no sub-agents)

- Phase 8.2: the lint's 77 warnings to 0, rules made errors. A `!` became a guard, a parameter (`highlight(editor,
  …)`, `resume(kept, resume)`), a type guard (`takes(event): event is … & { dataTransfer }`), or a constant
  (`SYSTEM_MONO`); one kept with an `eslint-disable-next-line` and its reason.
- Traps: `npx prettier --write $(git diff --name-only)` also formats the `.html` templates (new translation ids):
  pass `.ts` files only. A member moved by `ts-members.mjs --fix-order`, or any line added above a `$localize`,
  makes `extract.mjs --check` fail on locations only: run `extract.mjs` and commit `messages.xlf`.
- Phase 8.3: `EnforceCodeStyleInBuild` and `GenerateDocumentationFile` (IDE0005 needs it) in `Directory.Build.props`.
  Code metrics count a top-level `Program`'s local functions inside `<Main>$`: extracting one doesn't lower CA1502.
  CS9113 (unread primary-constructor parameter) found `ResponseStream` using the method's token on both sides of a
  `?:`: fixed with a test and a changelog line.

## Session of 2026-12-03 (second, one session, no sub-agents)

- Phase 9 finished: `tests/Sfe.Tests` (28 folders), client `app/core` and `app/files`, the notes, IDE0130.
- Fix on the way: `FileReplacing` retries a temp file's replace while Windows refuses it (a virus scanner holding a
  record just written made a chunk of an upload fail with 500, seen in `Sfe.Client.Tests`).
- Traps: a test folder named like a class (`Rights`, `AccessTokens`, a helper's `ApiContract`) hides the class; Prettier
  on templates rewraps `i18n` texts (new translation ids): `.ts` only; the bundler orders modules by path, so a
  client move changes minified names but nothing else.
- Phase 8.1: `npm run lint` (ESLint, warnings). `wizard-page.component.spec.ts` ("opens the wizard named in its
  address") waits four fixed turns for the lazy wizard: it failed twice while the .NET suite loaded the CPU, passed
  when idle; worth waiting on the element instead.
- Next: phase 8.2 (the lint's 77 warnings, then errors), `EnforceCodeStyleInBuild`, CI, then the plan's last item.

## Session of 2026-12-03 (one session, no sub-agents)

- Phase 9: `Api/Endpoints` (18 subfolders), `Core/Files` (9), `Core/Access` (9, with the `CommonPasswords/` list:
  `Sfe.Core.csproj` names its path), `Api/Security` (11); each with OpenAPI, routes and EF identical and the full
  suite passed.
- `move-to-folder.mjs` now adds the `using` where a moved type's extension method is called (`api.MapXEndpoints()`,
  `.RequireRight(…)`): such a file names no moved type. It over-matches common names (`.Check(`): the IDE0005 pass
  removes what is unused.
- A file at 400 lines that gains a `using` goes over: split it first in its own commit (done for `ScanEndpoints`,
  checked alone in a worktree at `HEAD`, committed with `git commit -- <paths>` while the move stayed staged).
- `OwnEmailRouteTests` (and the other mail tests) read `.eml` files through `MailFiles.LoadAsync`, which retries
  while another program (the virus scanner) holds a new file.
- Traps: a Python string with `\b` writes a backspace (use `String.raw` in Node, or the Edit tool); `run.mjs dotnet`
  right after a solution build can fail on a locked `rpswa.dswa.cache.json`: build once with `-m:1`, then run the
  suite with `-- --no-build`.

## Session of 2026-12-02 (evening 2, one session, no sub-agents)

- Phase 6 closed: `CoreServices` runs the Core's tests with the settings' levels and the connections' index sources
  (the accounts' tables and a first library row); `SettingsService`, `ConnectionIndexes`, `ConnectionIndexUpdates`
  take them as required, the "Core alone" code removed.
- Phase 9: `LegacyLogCategories` + `MovedLogCategories` (a `Logging` rule naming a moved class's old name applies to
  the new one), `move-to-folder.mjs`, `rename-in-notes.py`; seven folders moved (see the plan), each with OpenAPI,
  routes and EF identical and the full suite passed (3035; once per one or two folders).
- How a folder goes: write its grouping in the plan; refs "before" = the last "after"; run the tool once per
  subfolder; build; `dotnet format style --diagnostics IDE0005`; CSharpier on the changed files; the three format
  checks; doc build for CS1574; `references.mjs --only openapi,routes,ef`; `git add -A src tests`;
  `measure.mjs --check` (qualified crefs push comments past 120: `rewrap-comments.mjs <files>`);
  `rename-in-notes.py`; full suite in the background; tick and commit with the baseline.
- Traps: never name a subfolder like a top-level namespace or a class (`Library`, `Files`, `Uploads`, `Search`):
  it captures qualified names inside the folder (`Transfers/Library` was renamed `LibrarySide`). Files without a
  namespace (`Program.cs`) are reached only through their usings. A move of files a cref names in another file grows
  that comment line.

## Session of 2026-12-02 (final, one session, no sub-agents)

- Phase 7 client: `ts-members.mjs` (new): 233 `readonly`, 9 `protected`, 56 `private` (`--fix`), 132 classes sorted
  (`--fix-order`). Traps: a write inside a closure the constructor makes is a write (first run made such fields
  readonly: the build said so); a member another template reaches (`drops.drop($event)`) looks unused to the
  language service, so every template's expressions are read; a helper built from a `computed` goes with the
  computed values; a bare `this` handed to a helper blocks a move until its constructor is read (`--lazy-this`).
- CSS: `css-values.mjs` (new), 53 repeated values -> 0, names in `base/colors.css`; checked by expanding every new
  `var()` back and comparing with `HEAD`. `::backdrop` rules stay literal (older browsers give it no custom
  property).
- Fix: a folder-change listener's exception is logged (`FolderChangeListenerTests`, also on WSL).
- `npm test` 1773 passed, e2e quick set passed.

## Session of 2026-12-02 (latest, one session, no sub-agents)

- Banners: `account.css`, `files.css`, `folders.css`, `base.css` split into folders of parts (built client
  identical); TS banners gone: `search-box` (`tagTermAt` in `tags.ts`, `historyEntryTarget`), the operations
  panel's drag and drop in `ItemDrops` (pinned first in `transfer.spec`), the quick links' in `QuickLinkDrops`.
- Async suffixes: 208 methods renamed by `async-suffix.py` (new); OpenAPI and routes identical. Full .NET suite
  3028 passed, `npm test` 1773 passed.

## Session of 2026-12-02 (last, one session, no sub-agents)

- Phase 7 client: `ts-exports.mjs` (new: exported functions missing a doc comment or a return type); 54 doc
  comments and 7 return types written. `)!` assertions 127 -> 27 in 5 commits: `ConfigService.links` and
  `libraryLinks` throw as `value` does and replace `urls()!` / `config()!`; templates narrow once with `@let` or
  `@if (a() && b(); as x)`; methods take the value the template narrowed. `npm test` passed after each (1768);
  the .NET suite was not run (no server change).

## Session of 2026-12-02 (late, one session, no sub-agents)

- Phase 7 doc comments: Sfe.Core 842 -> 0 and Sfe.Api 575 -> 0 (CS1591 and CS1573), by folder, one commit each;
  OpenAPI and routes identical (neither project writes its documentation file). Two files at 400 lines split first
  (`AccessDbContext.Connections.cs`: EF model identical; `ConnectionWriteEndpoints.Transfer.cs`: OpenAPI and routes
  identical, its 18 tests run). Three broken crefs of the Api fixed.
- Tools: `doc-warnings.mjs --tree`, `inherit-doc-spec.py` (an `<inheritdoc/>` spec for overrides and interface
  members), `add-doc-comments.py` writes `<inheritdoc/>` and puts a `<summary>` on top of a `<param>`-only comment.
- The full suites were not run (comments, two partial-file splits with their tests); the three format checks pass.

## Session of 2026-12-02 (night, one session, no sub-agents)

- Phase 7 doc comments: `Data/Entities/Access`, `Tagging`, `Connections`, `Access` (its `<param>` tags),
  `FileTracking`, `Tasks` to 0 (Sfe.Core 1462 -> 842, CS1591 and CS1573 counted together); the broken crefs left
  in Sfe.Core fixed (none now). New tools: `doc-warnings.mjs` (what is missing, by folder) and
  `add-doc-comments.py` (writes `<summary>` and `<param>` tags from a hand-written spec; README).
- `SimilarVideoFinder` was at 399 lines: its pages of results moved into `SimilarVideoFinder.Results.cs` first
  (its tests run: 8 passed). Nothing else changed code; the full suites were not run (comments only, the build
  checks them).

## Session of 2026-12-02 (evening, one session, no sub-agents)

- Phase 6: `JobCompressions` and `JobMoves` take their services as required; the 4 classes left with optional
  services need test-infrastructure work first (written in the plan). `WebDavStorage`'s previews stay optional.
- Styles: `split-css.mjs` (new); `reader.css` and the 7 other stylesheets over 400 lines split into folders of
  parts, each file importing its parts in order; the built client identical each time. `npm test` passed (1768).
  The full .NET suite was not run (two one-line constructor changes, their areas' tests run: 359 passed).

## Session of 2026-12-02 (afternoon, one session, no sub-agents)

- Phase 5 closed: `measure.mjs` counts expression-bodied methods; `RightBuilders.Tenant` (`RightGrant`,
  `RightTexts`), `GoogleOAuth.ExchangeCodeAsync` (`GoogleCodeReturn`), `ScanCoordinator.Describe` (`ScanCounts`).
- Phase 6 client: the last 6 files under 400 lines (`csv-view`, `text-view`, `subtitles-view`,
  `image-editor.dialog`, `admin-page`, `file-transfers`).
- `edge` passed the full .NET suite (3028, 0 failed) and `npm test` (1768). Nothing pushed.

## Session of 2026-12-02 (day, a coordinator and 3 sub-agents at a time)

Seven agent batches, each in its own worktree, rebased and fast-forwarded into `edge` by the coordinator, which
wrote the baseline and the plan after each:
- Phase 5: `FileSearchService.SearchAsync` (`SearchAsk`), `FolderRuleService` (`FolderRuleUpdate`, `FolderMove`),
  `ArchiveReader` (`EntryLimits`, `ArchivePass`), `Archives.WalkAsync` (`ZipWalk`), `ArchiveCatalog.FindIn`
  (`PageBounds`), `ZipWriter.AddFileAsync` (`ZipEntrySource`), `SettingsService.WriteAsync` (`SettingScope`),
  `Archives.CompressAsync`. Many-parameter functions 12 -> 3.
- Phase 6 client: `archive-view`, `video-player`, `context-menu`, `api.service`, `viewer`, `listing.store`,
  `formats`, `settings-form.service`, `admin-sections`, `json-view` under 400 lines (16 -> 6 files over).
- Phase 7: every server folder's catches into `Try…` methods; one-section CSS banners as plain header comments;
  doc comments of 4 more folders.

The final `edge` passed the full .NET suite (3048 or more, 0 failed) and `npm test` (1761). Nothing pushed. No
worktrees or branches are left but `edge` and `main`.

**Next items, in order:**
1. Phase 9, the folders left in the plan's list (`tests/Sfe.Tests` by area, mirroring the new `src/` folders; the
   client folders need the tool's client side: imports, lazy routes, `messages.xlf`).
2. Phase 9's last items: IDE0130 as a warning, the notes' folders (`source-layout`, the areas' indexes).
3. Phase 8 (ESLint, `EnforceCodeStyleInBuild`, CI), then the plan and this file are deleted.

**Sub-agents (if used again):** one batch per agent, then a fresh agent for the next (contexts fill up after about
3–5 files or functions). Each works in its own worktree (`git worktree add -b readability-<x> <tmp>/sfe-wt-<x> edge`)
on files no other agent touches, commits there as `dev@otools.net`, runs the checks below, never edits
`baseline.json`, the plan, this file, readability.md or `AGENTS.md`, and ends with a report: commits, items done and
left, lines for the plan, traps. The coordinator rebases each branch on `edge` (in the agent's worktree, or
`git branch -f int-x <branch>; git rebase edge int-x`), fast-forwards, writes the baseline, ticks the plan, and runs
the full suites on the combined `edge` (agents test their branch alone). A client worktree keeps its
`node_modules` (`npm ci --prefer-offline` worked through the firewall): reuse it for the next client batch by
fast-forwarding it to `edge`. Test runs share 2 slots machine-wide (`slots.mjs`); Linux runs need an absolute
`SFE_LINUX_COPY` per agent. A batch also names the notes that mention moved files: update them on integration
(`check-links.mjs` doesn't see a file name that is still valid through a re-export).
## How to resume

1. Run the three format checks; take the next items above.
2. Take the open items of phases 5–7 from the plan's Progress list; tick each in the commit that does it.
3. One function or one class per commit, message `claude: refactoring: …`; no `CHANGELOG.md` line, no version bump.
4. Before a function whose paths no test pins, add the tests that pin them **in a commit before** the refactoring,
   and break the code once to see them fail.

## Checks for every commit

```sh
dotnet csharpier check .
dotnet format style Sfe.slnx --verify-no-changes --severity warn
dotnet format analyzers Sfe.slnx --verify-no-changes --severity warn
dotnet build Sfe.slnx -p:SfeSkipWebClient=true
node agents/tools/readability/references.mjs <temp>/after --only openapi,routes   # server routes or handlers
node agents/tools/readability/references.mjs <temp>/after --only ef               # anything under Data/
node agents/tools/readability/references.mjs <temp>/after --only client           # client changes
git diff --no-index <temp>/before <temp>/after                                     # nothing
set -o pipefail; dotnet test Sfe.slnx --no-build | grep -E " error |Failed |Passed!"   # ~8 min: in the background
cd C:/workspace/SimpleFileExplorer/src/Sfe.Web && npm test                        # client: a C:/ path, see below
node agents/tools/readability/measure.mjs --check ; node agents/tools/readability/measure.mjs --write-baseline
```

- Write the "before" references on the commit before the change (`git stash` the change, run, `git stash pop`; an
  untracked file cannot be named in `git stash push`: use `-u` on its folder).
- `routes.txt` of `[AsParameters]` changes differs in its `metadata` lines: compare it without them
  (`grep -v "^  metadata:"`); rights, folder scopes, policies and rate limits must stay identical.
- The client reference hashes each built file's content (chunk names left out): equal sizes are not enough.

## Patterns set so far (reuse them)

- **Route maps:** descriptions in fields by their route (`ExtractDescriptions.cs`), one `Map<Group>` per group or
  subject (`SplitRouteMaps.cs`, or by hand); registration order kept ([api-routes](api-routes.md)).
- **Handler parameters:** one services record per endpoints file bound with `[AsParameters]`
  (`ExploreServices`, `TextServices`, `LibraryRequest`…), its own file; query and header values in a request
  record in `<Area>Contracts.cs` with `[FromQuery(Name = "…")]`, defaults kept (`int Offset = 0`); route values
  stay handler parameters (OpenAPI documents a `long` inside a record as `integer` or `string`). Handlers over the
  limit only; one record may serve a handler that uses part of it (the services are singletons). A private helper
  over the limit takes the handler's record (`DeleteVerdict(FileServices …)`); one shared between endpoints files
  takes a small record of its own (`Refused(verdict, RefusedAttempt, …)`). Bodies start with
  `var (a, _, c) = services;` so they keep their names. A route served without a session (`Shared`) gets a record
  of its own: never make it resolve library services it did not take.
- **Query order:** a record's query values come in the OpenAPI document where the record is; a value that stays a
  parameter (a `long`) goes after it, and the values after that one stay parameters too (`LogFilter`, then
  `before`, `limit`), so the order is unchanged.
- **Tool for these:** `agents/tools/readability/handler_params.py` (rewrites a handler's parameter list and adds
  the deconstruction; a short script per endpoints file uses it).
- **File over its baseline after steps:** steps add lines, and a file already over 400 lines can't grow: split the
  file by subject into partial files first (`Trash.Restoring.cs`, `FileContent.Saving.cs`), or in the client move
  pure helpers to a new file or into an existing texts object (`archiveTexts.x`, no import line). Partials shorten
  files, not classes: the class split stays a phase 6 item.
- **Class split (phase 6):** new classes take the old class's `ILogger<Old>` (log categories and their level
  settings unchanged), are registered next to it with the same lifetime, and a static helper that moved is called
  by its type name (CS0176). A part sharing mutable state with the rest stays a partial file.
- **Long `Results<…>` types:** a fully qualified `using` alias at the top of the file lets helpers return the
  handler's union without changing what OpenAPI shows.

## Open work left on purpose

- **Constructors kept over 5 parameters:** `TrickplayService` (8: its `OnChange` subscription would move with a
  primary constructor), `ListingIndexer` and `ThumbnailService` (6 singletons each, under 8 dependencies: a record of
  services would only hide them).

## Environment traps that cost time

- `src/Sfe.Core/Access/FolderPolicies/PathFilter.cs` is `-text` in git and LF in the working copy: a script splitting
  on `\r\n` sees one line. Keep each file's own line ending.
- A doc build can run during a `--no-build` suite in the same worktree with its output elsewhere:
  `-p:IntermediateOutputPath=<tmp>/obj/ -o <tmp>/bin`.
- Doc comments: `doc-warnings.mjs --folder <f>` lists them; write a spec after reading each member, then
  `add-doc-comments.py` (README). A record with one `<param>` needs all of them (CS1573); a `<summary>` can't be
  added above an existing `<param>`-only comment (the tool says "not found": add it by hand or leave it). Comments
  add lines: a file near 400 goes over (`measure.mjs --check`), split it first in its own commit. A cref to a
  property a record inherits from its base fails (CS1574): name the base (`TaskScheduleInput.Path`), and a longer
  cref can push its line past 120.
- `git checkout -- <folder>` to undo a script's run also undid a file written by hand in that folder: name the
  script's files (`git checkout -- $(grep '^@ ' spec | cut -c3-)`).
- Feature work between sessions brings new warnings (2026-11-19: braces, unused usings, names, MSTest asserts,
  EF1002 in the connections epic's code): run the three format checks first when resuming, and fix what they find in
  their own commits (src, then tests) before the next item.
- `dotnet test` took 19 minutes on 2026-11-19 (2056 tests): over 10, so it needs the cron progress report
  ([long-runs](../environment/long-runs.md)).

- `npm test` from Git Bash fails every suite ("Vitest failed to find the runner") after `cd /c/workspace/…`; use
  `cd C:/workspace/…` or PowerShell ([testing-client](testing-client.md)).
- A background `dotnet test | grep` exits 0 when the build fails: `set -o pipefail`, and read the output.
- Don't edit sources while `run.mjs dotnet` builds, and don't stop it then: its build runs `npm ci` in `src/Sfe.Web`,
  and a stop in the middle leaves `node_modules` emptied (the next build fails with EACCES; `npm ci` again, which
  needs the npm registry). Finish the edits first, then start the run.
- The full suite keeps about 3 cores busy (its tests mostly wait): work on the next item meanwhile in a git worktree
  (`git worktree add -b readability-next <tmp>/sfe-wt edge`), rebased on `edge` and fast-forwarded into it once
  `edge`'s run has passed. In the worktree: builds and `run.mjs dotnet` with `-p:SfeSkipWebClient=true` (no
  `node_modules` there: never a junction to the main one, a build's `npm ci` would empty it), the readability tools
  with `NODE_PATH=<repo>/src/Sfe.Web/node_modules`, the Linux tests with `SFE_REPO` naming the worktree.
- A mutation check (a line removed to see a pinning test fail) restored with `mv` or `cp -p` gives the file back its
  old time: the next build skips it and tests the mutated code. `touch` it, or restore with plain `cp`.
- `measure.mjs` reads only the files git tracks: a new file is not measured (nor counted in `--check`) until
  `git add` (or `git add -N`). `SettingsValidation.cs` passed at 411 lines that way; add new files first.
- While a suite runs in the worktree, don't build there: the test host holds its DLLs (the build fails to copy them).
- `dotnet test --no-build` lets you edit sources while it runs, but not build (the tests' DLLs are locked).
- Runs over 10 minutes report every 30 minutes through a cron task ([long-runs](../environment/long-runs.md)).
- Python heredocs in Git Bash mangle `\n` and `\\`: write a script file, or use the editor's edit tool.
- `git checkout -- <folder>` also undoes uncommitted work in it: commit or stash each step first.
- One endpoints file per commit without waiting: while one file's `dotnet test --no-build` runs, apply the next
  file's script (sources only, no build) once `--write-baseline` has run, and `git add` only the tested file's
  paths when committing.
- `grep -r … src` from Git Bash walks `src/Sfe.Web/node_modules` and stalls past 2 minutes: use the editor's search
  (ripgrep) or name the folder (`src/Sfe.Core`).
- After a services record, the build (not `dotnet format`) warns of `using`s left unused (IDE0005) in the endpoints
  file and in the record's file: read the build's warnings, remove them, build again.
- The "after" references of one endpoints file are the "before" of the next: no stash needed when going file by file.
- Tests read handlers by reflection (`AccessTests.EveryRouteTakingAPathSaysHowFolderRulesApply` looks for a path in
  parameters and in the records they bind): an `[AsParameters]` record can change what they see; run the full suite
  after each endpoints file, not only the route tests.
- The 2026-12 security work grew files already over 400 lines without splitting them (a refactoring of its own, not
  done): `SessionEndpoints.cs`, `AccessService.cs`, `AccessEndpoints.cs`, `RightCatalog.cs`, `FileEndpoints.cs`,
  `InstallationSettings.cs`, `api.service.ts`, `reader.css`; `exposure-texts.ts` has 7 long `$localize` lines and
  `exposure-check.component.html` 1. `measure.mjs --check` named them; the baseline took them in on 2026-12-01
  (`7f9ea5f4`).
- Test slots (`agents/tools/tests/slots.mjs`): 2 runs at once on the machine; a run waits for a slot (more than 10
  minutes when agents work in parallel), and a worktree can't be built while its run waits. `run.mjs` keeps the run
  folders of the last 6 hours (it kept 10 before, and parallel runs deleted each other's reports).
- `measure.mjs --check` prints "Better than the baseline" after "Worse than…": a `tail -1` hides a failure; read
  the whole output.
- `git add -N` entries block `git stash` and `git cherry-pick`: back the files up and `git reset <file>` first.
  `git add -p` is interactive (not available to agents): to commit one of several changes to a shared file, save
  it, remove the other changes, commit, then restore it.
- `dotnet format style --diagnostics IDE0005 --severity warn` removes the `using`s a split left unused in one pass.
- `references.mjs` builds and runs tests itself: run it before the next edit.
- `StringAssert.Contains(body, ProblemTypes.ReadOnly)` passes with the wrong problem type (the message says
  "read-only" too): compare the JSON `type` property.
- Client: Angular drops whitespace-only text nodes (inside `@if`/`@for` too), so breaking template lines between
  elements keeps the build identical (`references.mjs --only client`). A long static `title` can't wrap (the
  newline stays in the value): a `$localize` field with `\` continuations keeps the message id, then
  `extract.mjs` rewrites the source file.
- Prettier `--check` in a CRLF worktree flags every file: `--end-of-line auto`.
- Under load, `wizard-page.component.spec` "opens the wizard named in its address" (a fixed few turns) and the
  e2e change feed's 429 fail now and then; `ExploreRouteTests.AnArchiveWhoseNamesAreEncryptedIsExtractedWithItsUnlock`
  failed once in a full run (access denied moving the partial folder) and passed 5 times alone. Rerun before
  looking for a cause.
- A `sed -i` in Git Bash turns a CRLF file into LF, and raw-string descriptions then change in the OpenAPI document
  (`\r\n` to `\n`): edit with Python (`newline=''`) or the editor, and check the file is still CRLF before
  `references.mjs`.
- `rewrap-comments.mjs` on a folder rewraps files outside the commit's subject too: pass it file paths.
- A run that waits for a test slot builds when it gets one: files written meanwhile are compiled into that run.
- `%TEMP%/sfe-tests` is the .NET suite's own temp folder: name test worktrees otherwise (`sfe-rtests`).
- A test base class can't share `_name` fields (`.editorconfig` warns on visible fields not in PascalCase): give
  each class its own fixture, or split one fixture's tests into partial files.
- `dotnet format style Sfe.slnx --diagnostics IDE0005 --severity info --include <files>` cleans `using`s of new
  files not committed yet. `dotnet test --list-tests` output is binary to grep: `grep -a`.
- Under load, connection-index tests fail now and then with `ObjectDisposedException … SQLitePCL.sqlite3` in
  `SqliteOpenGate.Open` (or "The connection's index was not synced"); they pass alone (seen 3 times on
  2026-12-01, not caused by the refactoring). Worth a look as a race of its own.
- Under load, `ArchiveCatalogsTests.ABuildNobodyWaitsForIsDropped` failed once ("given up: nothing built") in a
  filtered run of 181 tests and passed 3 times alone (2026-12-02).
- Stylesheets: cut only at consecutive lines (`split-css.mjs` keeps every rule in order); a part's subject can be
  wrong under an old file name (`trickplay.css` held the tag manager and the dialogs on phones): name the part by what
  it holds. Comments are free to change (the build drops them); `references.mjs --only client` must stay identical.
- `SFE_LINUX_COPY` takes an absolute Linux path (`/home/<user>/sfe-<name>`): a quoted `$HOME/…` passed through
  `WSLENV` is not expanded, and the script then copies the repository into a folder named `$HOME` inside it.
- Never run `rewrap-comments.mjs` on `src` or `tests`: it rewraps every comment paragraph in hundreds of files.
  Name the files.
- `npx prettier --write <glob>` rewrites the line endings of other specs in a CRLF working copy: name the files.
  `prettier --check` flags untouched files there for the same reason.
- `measure.mjs` counts characters; `awk length` counts bytes (curly quotes count 3).
- Templates (`.html`) are formatted by hand, not by Prettier (the committed ones aren't Prettier's layout):
  `npx prettier --write` on a template rewrites all of it. Name only `.ts` files.
- `ng build --configuration development` writes into `src/Sfe.Api/wwwroot`: to type-check templates
  (`strictTemplates`), add `--output-path <tmp>/sfe-typecheck`. `npm run build` then cleans `wwwroot` if needed.
- A `@let` in a template is narrowed by the `@if` / `@else if` guards after it, inside event handlers too (checked
  by a deliberate null use failing the build): it replaces `x()!` in `@else` branches, where `as` can't alias.
- `config.service.spec` "withVersion marks the addresses…" failed once in a full `npm test` (a listing spec marks
  `a.jpg` saved in module state shared across spec files) and passed on the rerun.
- `run.mjs web` leaves a `vitest.json` in its run folder: two runs' tests can be compared by name.
- `run.mjs` and `references.mjs` work on the repository their own file is in: from a worktree, run the worktree's
  copy (`node agents/tools/tests/run.mjs` there), not the main checkout's by its path, or the main checkout is tested.
- Python reading its script from a Git Bash heredoc (`python - <<'EOF'`) reads it in the console's code page: curly
  quotes then never match. Use `python -X utf8 -`; a backslash in the heredoc may still be eaten (write `chr(92)`).
- A rename across many files (`token` → `cancellationToken`, 2026-12-02): rename the declarations, then let the
  build's CS0103 errors (file, line, column) say each use to rename, round by round; a remaining `token` then binds to
  its own declaration. A longer name can make CSharpier wrap a statement (IDE0011 braces) or push a function over 60
  lines: run the format checks and `measure.mjs --check` after.
- The e2e quick set in a worktree needs `npm ci` there first (no junction to the main `node_modules`); its first
  server build fails with "No file exists for the asset" and is retried by itself.
- Endpoint splits into partial files keep OpenAPI and routes identical, metadata included; a services record
  (`[AsParameters]`) of services only kept them identical too (2026-12-02).
- CSharpier puts each member of an object initializer of 3 or more on its own line: a properties-only parameter
  record makes inline test calls tall. Build it in a local or a test helper; a positional record of 2–3 obvious
  values stays on one line. It can also wrap a brace-less `foreach` body (IDE0011): run the style check after.
- `SortField`'s `default` is `Name`, not `Path`.
- `git stash` in a worktree while a `run.mjs web` waits for a test slot makes that run test the stashed state:
  rerun after `stash pop`.
- A plain helper class's host interface types values as `() => T`, not `Signal<T>` (a lambda is not a `Signal`:
  TS2322). A field initialiser reading a constructor parameter property is risky with ES2022: read it inside the
  `computed` lambdas.
- `npx prettier` from the wrong folder downloads its own prettier: check the `cd` before chaining.
- `run.mjs dotnet -- --no-build` on a fresh build lets you edit the next item's sources during the suite; build
  again before running anything else.
- Environment variables set before `run.mjs` reach the tests: an opt-in probe test (byte-for-byte checks of output
  before and after) can read a folder from `SFE_…_PROBE` and return early without it; never commit it.
- Git Bash rewrites an argument starting with `///` (MSYS path conversion: `/// <summary>` arrives as
  `// <summary>`): put such text in the script file.
- Git Bash `grep -c $'\r$'` says 0 on CRLF files: check endings with `git ls-files --eol <files>`.
- A second, detached worktree for test runs (`git worktree add --detach <tmp>/sfe-rtests-x <branch>`, checked out
  again before each run) lets the suite run while building and committing goes on in the work worktree.
- `catch (Exception ex)` with its `when (…)` on the next line looks bare to a line-based scan: read the next line.
- Doc comments: CSharpier puts a blank line between members once one has a comment (a list of `DbSet`s or constants
  grows by two lines each): a file near 400 goes over, split it first. `doc-warnings.mjs` lists CS1591/CS1573 only:
  build with `-p:GenerateDocumentationFile=true` and grep `CS157` for crefs that don't resolve.
- Doc comments of a `[AsParameters]` record or a contract don't reach the OpenAPI document while the Api writes no
  documentation file (checked with `references.mjs --only openapi,routes`): turning that file on would change it.
- Bash `while read` drops backslashes of Windows paths (`Endpoints\File.cs`): read warnings lists from Python.
- A helper may take the store itself as its host (`new ListingReveal(this)`) when the host interface declares
  `() => T` members: those members must be public and read lazily.
- `run.mjs web … | tail -2` can cut off the result (a failed run ends with "full output: …"): read the summary or
  `vitest.json`.
- A spec line fixed after its commit: `git commit --fixup <hash>` then
  `GIT_SEQUENCE_EDITOR=: git rebase -i --autosquash <base>` runs without an editor.
- `messages.xlf` after a split: extraction follows file order, so units may be reordered; compare the set of ids
  and texts, not the diff.
- A `&&` chain after `measure.mjs --check` doesn't stop a commit (it exits 0 when worse, and a `grep` for "Worse"
  succeeds either way): read its output before committing.
- Client split into plain helper classes created in field initialisers: host callbacks stay lazy
  (`() => this.x()`), fields declared later are not set yet; pass an object eagerly only when declared above.
  Template-only forwarders can be one-line arrow fields (`protected readonly onX = (e) => this.helper.x(e);`).
- Moving client code into classes changes chunk content hashes (`references.mjs --only client` is no longer
  identical): the specs, unchanged, are the check; say which chunks changed in the commit message.
- To integrate an agent's batch while it keeps working: `git branch -f int-x <its last reported commit>`,
  `git rebase edge int-x`, fast-forward `edge`. Its later rebase drops those commits as already applied.
- `$localize` texts moved to a new file: run `node agents/tools/i18n/extract.mjs` before committing (its `--check`
  fails otherwise); with several commits pending, regenerate it for each commit's state.
- `run.mjs dotnet` can fail its build with "No file exists for the asset … chunk-….js" after client builds (the
  run reports exit 0 with the build error): run it again.
- A doc-file build (`-p:GenerateDocumentationFile=true`) shows warnings the normal build hides: CS1734 paramrefs in
  `FileEndpoints.ReadOnlyThroughLink` and `ExposureCheck.SecondStepItem`, CS0419 in `OpenConnection.cs`, CS9113 in
  `ArchiveEndpoints.ResponseStream` (all there before 2026-12-02's rename; worth a small fix commit).
- A Git Bash glob on a `$TEMP` path (backslashes) matches nothing: name the files, or use a `/`-path.

# Readability refactoring: handover

Files: [readability-refactoring-plan](readability-refactoring-plan.md) (the checklist and each phase's traps),
[readability](readability.md) (the rules), `agents/tools/readability/` (the tools, their
[README](../../tools/readability/README.md)). For the next session that continues the plan; delete it with the plan
(phase 8).

## Where it stands (2026-12-01, `edge`)

| Phase | State |
|---|---|
| 0 Safety net | done |
| 1 Formatting | done (`dotnet format`) |
| 2 Long lines | done: CSharpier (C#) and Prettier (client) at 120 columns, comments and strings by scripts |
| 3 One type per file, `models.ts` by area | done |
| 4 Templates | moves and line breaks done; the **tidy by hand** is open (see below) |
| 5 Functions | **in progress**: route maps, `[AsParameters]`, EF, DI, `ArchiveExtractor.Extract`, `EditableSettings`, `Validate` done; the core functions next |
| 6–8 | not started |

What is still over the limits (`node agents/tools/readability/measure.mjs`):

| | server | client | templates |
|---|---|---|---|
| lines over 120 | 22 | 16 | 73 |
| functions over 60 lines | 62 | 9 | |
| nested deeper than 3 | 16 | 7 | |
| more than 5 parameters | 41 | 2 | |
| classes over 8 dependencies | 6 | 5 | |
| files over 400 lines | 29 | 17 | 2 (`admin-page`, `archive-view`) |

## How to resume

1. Read the plan's Progress list: take the **first unticked item of phase 5**, then the core functions in the order
   listed. Tick each item in the commit that does it. Paused 2026-12-01 after
   `SettingsService.Validate` (tree clean); next: `SettingsService.SaveChangesAsync` (pin its paths first).
2. One function (or one endpoints file for `[AsParameters]`) per commit, message `claude: refactoring: …`; no
   `CHANGELOG.md` line, no version bump.
3. Before a function whose paths no test pins (most core functions of phase 5: `ArchiveExtractor.Extract`,
   `FileJobs.ExtractAsync`, `SettingsService.Validate`…), add the tests that pin them **in a commit before** the
   refactoring.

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

## Open work outside phase 5 (left on purpose)

- **Phase 4** is done (2026-12-01): template and client `.ts` lines over 120 are at 0, no template over 400 lines.
- **Client functions left:** `uploads.add`/`upload` (after `uploads.ts` is split), the `viewer` computed (104),
  `csv-view.onTableKeydown` (67), `quick-links.targetEntries` (62).
- **Constructors kept over 5 parameters:** `TrickplayService` (8: its `OnChange` subscription would move with a
  primary constructor).

## Environment traps that cost time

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
- `SFE_LINUX_COPY` takes an absolute Linux path (`/home/<user>/sfe-<name>`): a quoted `$HOME/…` passed through
  `WSLENV` is not expanded, and the script then copies the repository into a folder named `$HOME` inside it.

# Readability refactoring: handover

Files: [readability-refactoring-plan](readability-refactoring-plan.md) (the checklist and each phase's traps),
[readability](readability.md) (the rules), `agents/tools/readability/` (the tools, their
[README](../../tools/readability/README.md)). For the next session that continues the plan; delete it with the plan
(phase 8).

## Where it stands (2026-12-01 evening, `edge`)

| Phase | State |
|---|---|
| 0–3 | done |
| 4 Templates | done (template and client `.ts` lines over 120 at 0, no template over 400 lines) |
| 5 Functions | nearly done: the server list except `FileJobs` (`RunAsync` 108, `ItemAsync` 96, `CopyAsync` 9 params, `MoveAsync` 8) and a few listed in the plan; the client except `uploads.add`/`upload`, `viewer`'s computed, `csv-view.onTableKeydown`, `quick-links.targetEntries` |
| 6 Classes | in progress: `Trash`, `PathMoves`, `FileOperations`, `Uploads`, `TrickplayService`, `TagService`, `DirectoryIndexer`, `RelinkService` done; `ArchiveCatalog`, `ArchiveReader`, `Archives`, `SettingsService`, `LibraryBrowser`, `KeepAliveService` done on `readability-media` (see below); `FileJobs`, `AccessService`, `RightCatalog`, the big endpoints files and the client components open |
| 7 Rules no tool measures | server test files over 800 lines split, client specs too; `catch (Exception)`, doc comments, async, client assertions open |
| 8 Checks | not started |
| 9 Folders and namespaces | planned (after 6) |

Still over the limits on `edge` (`measure.mjs`, before `readability-media` is in): server 15 files over 400 lines,
5 functions over 60 lines, 31 with more than 5 parameters, 1 class over 8 dependencies; client 17 files over 400,
3 long functions, 5 heavy classes; 8 style files over 400 (`reader.css` first).

## Work paused on 2026-12-01 (resume here)

The session ran 4–5 agents in parallel, each in its own git worktree (`<tmp>` = the system temp folder), and the lead
integrated their branches. Paused for usage limits; nothing pushed.

| Branch (worktree `<tmp>/sfe-<name>`) | State at the pause | To do first |
|---|---|---|
| `readability-media` | 10 commits ready (`ArchiveCatalog` …`KeepAliveService`), rebased on `edge`, full suite passed on the branch | fast-forward `edge`, full suite, tick the plan (lines in its commit messages), `--write-baseline` |
| `readability-files` | phase 7: `3901e3d6`, 4 commits after its phase 6 batch (on `edge`): broad catches in `Try…` methods (none narrowed), doc comments of `Core/Files`; targeted tests passed, no full suite yet | full suite and Linux, integrate; then docs of `Transfers` (49) and `Sync` (24), async names (`token` → `cancellationToken`, ~56), `ItemsBeingWritten.Raise` drops a listener's exception unlogged (decide) |
| `readability-api` | `fdf54a04`, 5 commits: 6-parameter functions (services records, `MovedRules`), `RightCatalog` pinned (`RightCatalog/catalog.txt`) and split by area (655 → 79), `AccessService` partials (808 → 141), `LibraryEndpoints` split (no full suite on that one); the stash "api: AccessEndpoints split" (builds, references identical, untested) | full suite, then integrate; open: `FileSearchService.SearchAsync`, `FolderRuleService.SetAsync`/`BeginMoveAsync` (callers in `FileJobs`, `FileOperations`, ~60 tests), `SessionEndpoints`/`FileEndpoints`/`ExploreEndpoints` splits (drafts in the agent's temp folder, not building) |
| `readability-client` | `e4e3431b`, 7 commits: `uploads.ts` split and `add`/`upload` in steps, `QuickLinksComponent`, `MainMenuComponent`, `FolderMenu`, `LibraryPageComponent` (dependencies ≤ 8); unit specs passed per commit | full web suite and the e2e quick set, then integrate; open: `ViewerComponent` (12), 15 files over 400 lines, the viewer computed, `csv-view.onTableKeydown`, client phase 7, the "Copy link" toast code written 3 times |
| `readability-tests` | nothing new after batch 2 (on `edge`); the stash "batch3 wip" (`git stash list`): a `Recurrence` record for `ScheduleCalculator.Next`/`NextRuns` and `TaskHistory.Run(row)`, builds, untested | check and commit the stash; `catch (Exception)` in Connections, Mail, Tasks, Logs reviewed: none to narrow, the logged ones to move into `Try…` methods; ~386 public members without doc comments (many `<inheritdoc/>`) |
| `readability-lead` | equal to `edge`; next: `FileJobs` (below) | |

Stashes are shared by all worktrees: pick them by message from `git stash list`, apply each in its own
worktree. Uncommitted on the main checkout at the pause: the plan, `readability.md` and this file (ticks of the last round),
committed with the pause if the suite on `edge` passed; else check `git status` first.

**Integrating a branch:** `git -C <worktree> status` clean, `git branch -f int-x <last checked commit>`,
`git rebase edge int-x` (commits already on `edge` drop out), `git merge --ff-only int-x` on `edge`, then the full
suite with the web client (`run.mjs dotnet web`; the first .NET build after client changes may fail with "No file
exists for the asset": run it again), tick the plan, `measure.mjs --write-baseline`, commit. Never fast-forward to
commits the agent hasn't reported as checked.

**`FileJobs` (the lead's next item, phase 5 + 6 together):** pin `RunAsync`'s "the folder they would go to was not
found" first (no test has it). Split planned: `FileJobs` keeps `Start`, `RunAsync` in steps and `Dispose`;
`FileTransfers` (`ItemAsync`, merges), `JobMoves` (`MoveAsync`, `RemoveEmptiedAsync`), `JobCopies` (`CopyAsync`),
`JobExtractions` (+ `ExtractedPlacing`), `JobCompressions` (+ zip placing), `IndexPathLength` (the index's path
limit), `NoRoomException` in its own file; a `JobItem` record (path, source, destination, their library paths,
folder) and a `JobTarget` (path, full) for the parameters; the copied folders kept on `JobRun`; `PartialItems`
registered once and shared; every new class logs as `FileJobs`. Then `LibraryCopies.AfterAsync` (7) and
`FolderAsync` (6) take the record.

**Sub-agents (if used again):** one batch per agent, then a fresh agent for the next (contexts fill up). Each works
in its own worktree on its own files, commits there as `dev@otools.net`, runs the checks below, never edits
`baseline.json`, the plan, this file or `AGENTS.md`, and ends with a report: commits, items done and left, lines for
the plan, traps. Test runs share 2 slots machine-wide (`slots.mjs`); Linux runs need an absolute
`SFE_LINUX_COPY` per agent.

## How to resume

1. Integrate `readability-media` (table above), then each other branch as its agent's report or its last commits
   show it checked.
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
- Never run `rewrap-comments.mjs` on `src` or `tests`: it rewraps every comment paragraph in hundreds of files.
  Name the files.
- `npx prettier --write <glob>` rewrites the line endings of other specs in a CRLF working copy: name the files.
  `prettier --check` flags untouched files there for the same reason.
- `measure.mjs` counts characters; `awk length` counts bytes (curly quotes count 3).
- `run.mjs web` leaves a `vitest.json` in its run folder: two runs' tests can be compared by name.
- To integrate an agent's batch while it keeps working: `git branch -f int-x <its last reported commit>`,
  `git rebase edge int-x`, fast-forward `edge`. Its later rebase drops those commits as already applied.

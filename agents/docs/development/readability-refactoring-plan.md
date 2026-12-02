# Plan: bringing the code to the readability rules

Files: the whole of `src/` and `tests/`; tools `agents/tools/readability/measure.mjs`, `.editorconfig`. The rules are
[readability](readability.md) and [code-style](code-style.md); this plan says **in what order** existing code is
brought to them, what each step must check, and the traps met on the way. Delete it once phase 8 is done (see
[AGENTS.md](../../../AGENTS.md), "Keeping these notes current").

Resuming in a new session: start with the [handover](readability-handover.md).

## Starting point (measured 2026-11-12 on `edge` at `c815d64`)

| Measure | Server | Server tests | Client | Client tests | e2e | Styles |
|---|---|---|---|---|---|---|
| lines > 120 characters | 2757 | 1727 | 2314 | 789 | 141 | 145 |
| files over the limit (400; tests 800) | 21 | 4 | 17 | 2 | 0 | 1 |
| functions > 60 lines | 48 | | 7 | | | |
| functions nested > 3 | 15 | | 7 | | | |
| functions > 5 parameters | 119 | | 2 | | | |
| classes > 8 dependencies | 6 | | 6 | | | |
| inline templates > 40 lines | | | 56 | | | |
| C# files with several types | 106 | | | | | |

Not measured by the tool, counted with `grep` (outside `node_modules` and migrations): 162 `catch (Exception`,
10 optional services in constructors (`Type? name = null`), 105 `)!` assertions in client code, 3 `any`,
79 section banners, 0 `TODO`. `dotnet format Sfe.slnx --verify-no-changes --severity warn`: about 285 findings
(118 IDE0011 braces, 92 whitespace, 28 IDE1006 names, 17 IDE0005 unused usings, 8 import order, 13 MSTEST0037 and
6 CA1416 in tests, 2 charset, 1 IDE0052, 1 IDE0044).

**Done when:** `measure.mjs` shows 0 everywhere (or only exceptions written in a comment at the code, as
[readability](readability.md) allows), the formatters' checks pass (see Phase 2), and phase 8's checks run in CI so
the numbers stay at 0.

## Progress

The work is spread over many sessions. **A session takes the first unticked items in order** (within a phase, items
may be taken in any order), reads the phase's section below, and ticks each item **in the commit that does it**,
with what's worth knowing in a few words after it (a trap met, a hash for `.git-blame-ignore-revs`). An item found
too big is split into sub-items here before starting it. A new trap found on the way goes in the phase's section.

### Phase 0: safety net

- [x] `.git-blame-ignore-revs` at the root, `git config blame.ignoreRevsFile` in
  [commands](../environment/commands.md)
- [x] `measure.mjs --check` / `--write-baseline`, `agents/tools/readability/baseline.json`, README (baseline written
  2026-11-12: 559 files over a limit)
- [x] Reference outputs: `references.mjs` (OpenAPI through `OpenApiExportTests`, EF pending model changes, client
  build files and sizes); two runs on the same code are identical

### Phase 1: formatting

- [x] `dotnet format` over `src/` (diff reviewed for renames): the IDE1006 renames and 5 braces of `if`/`else`
  chains done by hand; the braces grew the baseline (file lines +151, long functions +2, deep +1), accepted
- [x] `dotnet format` over `tests/`, plus the MSTest asserts, CA1416, IDE0052, IDE0044 by hand (two of the
  fixer's asserts did not compile, see the traps)
- [x] Hashes of both in `.git-blame-ignore-revs`; `dotnet format --verify-no-changes` passes (`40efee5`,
  `1d14721`; after it: server 2749 long lines, 50 long functions, 16 deep, 119 with many parameters)

### Phase 2: long lines (numbers: lines over 120 characters on 2026-11-12)

Done with formatters (decided 2026-11-12: CSharpier and Prettier for the whole repository, checked from then on),
then by hand for what they leave: comments and long strings. One commit per step and area.

- [x] Tools: CSharpier 1.4.0 (`dotnet-tools.json`, `.csharpierrc.yaml`, `.csharpierignore`), Prettier 3.10.1
  (`src/Sfe.Web`, `.prettierrc.json`), `rewrap-comments.mjs`; IDE0055 off; checks become CSharpier +
  `dotnet format style` + `dotnet format analyzers`
- [x] CSharpier over `src/` (with `dotnet format style` adding the braces of wrapped statements): long lines
  2749 -> 845 (621 of them comments), but functions over 60 lines 50 -> 88 and nested ones 14 -> 21 (braces added
  to wrapped `if`s count now); `measure.mjs` taught CSharpier's layout first
- [x] CSharpier over `tests/` (82 files; server tests' long lines 1724 -> 70)
- [x] Comments rewrapped: server and server tests 
  (656 paragraphs; one `<see cref>` longer than a line left)
- [x] Long strings of the server, split (`split-strings.mjs`: 137 splits, one SQL `FormattableString` by hand);
  OpenAPI document identical
- [x] OpenAPI descriptions in raw strings rewrapped (`rewrap-descriptions.mjs`, 43 paragraphs): the document
  differs only in its descriptions' line breaks (identical with whitespace collapsed; Markdown renders the same)
- [x] Long strings of the server tests (8 splits, 9 by hand; 4 lines of ffmpeg output kept as printed)
- [x] Prettier over the client (`src/Sfe.Web/src`: TypeScript, CSS, `index.html`); `npm run format` /
  `format:check`; long lines 2314 -> 312; client build: every chunk the same size
- [x] Prettier over the e2e tests (in `npm run format` of `src/Sfe.Web`; `npm run typecheck` of the e2e passes)
- [x] Comments of the client and e2e rewrapped (147 paragraphs; one-line `/** … */` take the block form)
- [x] Long strings of the client and e2e split (`split-strings-ts.mjs`, 242 splits; client build identical in size)
- [x] What is left over 120 in the client, e2e and styles, by hand (`measure.mjs --area client`); lines of inline
  templates wait for phase 4
- [x] Hashes of the formatter commits in `.git-blame-ignore-revs` (the 11 mechanical ones; the commits by hand
  stay visible to blame). Phase 2 done 2026-11-12: lines over 120: server 1 (a `<see cref>`), server tests 4,
  client 1132 (all in inline templates, phase 4), client tests 1, e2e 0, styles 0

### Phase 3: one type per file, `models.ts` by area

- [x] `Sfe.Api/Endpoints` (29 files): routes + `<Area>Contracts.cs`, one commit with `split-types/SplitTypes.cs`
  (107 types; OpenAPI identical)
- [x] `Sfe.Core/Files` (16, `FileJobs` records and enums included, the class left for phase 6): 68 types, subfolders too
- [x] `Sfe.Core/Access` (10), `Sfe.Api/Security` (9): 43 types
- [x] `Sfe.Core/Options` (`SfeOptions.cs` by section) and `Settings` (5, `EditableSettings`): 67 types;
  `EditableSettingsModels.cs` 184 lines, `SfeOptions.cs` 817 -> 86
- [x] `Sfe.Core/Data` (5; `has-pending-model-changes` checked), `FileTracking` (5): 23 types, no model change
- [x] Rest of the server (about 25 files in 14 folders): 61 types
- [x] OpenAPI document identical to phase 0's reference (checked after each commit; EF models unchanged too)
- [x] Client: `core/models.ts` split by area, re-exported (`split-models.mjs`): 14 area files, 6 shared ones in
  `core/` by subject (none over 160 lines); client build: `main.js` 35 bytes apart (two guards moved)
- [x] Client: importers moved to the new files, then re-exports removed (`split-models.mjs --imports`: 164
  files in one commit, the tool doing what the plan meant to do area by area); client build within a few bytes
  per chunk (guards imported from other modules)

- Phase 3 done 2026-11-13: C# files with several types 106 -> 0 (492 server files); the 8 move commits are in
  `.git-blame-ignore-revs`

### Phase 4: templates (56 inline templates over 40 lines)

Move to `.html` (one commit per line):

- [x] `access/` (7), `account/` (4), `admin/` (2): `move-templates.mjs`; client build identical
- [x] `formats/` (10): client build identical
- [x] `library/` (10): client build identical
- [x] `files/` (6), `tags/` (3), `tasks/` (3), `tracking/` (3): client build identical
- [x] `editor/`, `logs/`, `menus/`, `migration/`, `player/`, `settings/`, `shared/`,
  `trickplay/` (1 each): client build identical

Tidy, one component per commit, worst first (add one line per component when starting):

- [x] Mechanical part, all templates (`break-template-lines.mjs`): long tags one attribute per line, long text
  wrapped, inline templates too; the 20 inline templates this took past 40 lines moved as well. Client build
  identical (content hashes) after each commit. Lines over 120 in templates: 886 -> 120; client `.ts` 153 -> 11
- [x] By hand, what is left (2026-11-13): about 49 lines with a long `{{ }}` and 41 with one long binding (a
  `computed()` each, with its spec), 41 SVG path lines of `icon-sprite` (a constant per path, or an exception),
  2 control-flow lines; `admin-page.component.html` (467 lines) and `archive-view.component.html` (403) over 400.
  Done 2026-12-01: computeds, methods or `$localize` fields (a long static `title` can't wrap), the rest broken
  between elements (build identical); `icon-sprite`'s path data wrapped at spaces (SVG separators), no constants
- [x] `admin-page` (2026-12-01): level tabs, save bar, search box and search results in child components on their
  own elements (attribute selectors); 516 -> 386 lines
- [x] `archive-view` (2026-12-01): the password form in `ArchivePasswordComponent`; 401 -> 377
- [x] `space-detail`, `setup-page`, `account-editor`, `settings-panel`, `migration-page`, `folder-access`,
  `tasks-section`, and the rest: template lines over 120 characters 73 -> 0, client `.ts` 16 -> 0 (2026-12-01)

### Phase 5: long, deep and many-parameter functions

- [x] Route maps: `MapFileEndpoints`, `MapTagEndpoints`, `MapExploreEndpoints`, `MapLibraryEndpoints`, others over 60
  (`ExtractDescriptions.cs`: 70 descriptions into fields; `SplitRouteMaps.cs`, by hand for single-group maps; none
  over 60 now; OpenAPI and `routes.txt` identical)
- [x] `[AsParameters]`: `ExploreEndpoints` (List, Search, GetText, Extract, GetEntry, OpenEntryAsync, Unlock,
  GetEntryAt): `ExploreServices` and request records; OpenAPI identical, routes' guards identical
- [x] `[AsParameters]`: `LibraryEndpoints`, `TextEndpoints`, `EditorEndpoints`, `ConfigEndpoints`
  (`handler_params.py`; OpenAPI identical, defaults included; `AccessTests` reads a path as text, not `Paths`)
- [x] `[AsParameters]`: the other endpoints files (one item each when started)
  - [x] `FileEndpoints`: `FileServices`, `TrashServices`, `FileJobServices`; `Refused` takes a `RefusedAttempt`
    (who, path, action; TextEndpoints' calls too), `DeleteVerdict` the `FileServices`; OpenAPI and guards identical
    (many-parameter functions 95 -> 84)
  - [x] `PropertyEndpoints`: `PropertyServices` (its logger too, so that `Get` takes 5)
  - [x] `FileTrackingEndpoints`: `FileTrackingServices`, `TrackingPageQuery` (`path`, `after`, `limit`, defaults
    kept)
  - [x] `UploadEndpoints`: `UploadServices` (`offset` stays a parameter: a `long`)
  - [x] `SessionEndpoints`: `SessionServices` (server services only: the routes run before a library is chosen)
  - [x] `FolderRuleEndpoints`: `FolderRuleServices` (`tenant`, `path` stay parameters); many-parameter
    functions of the server 82 -> 62 over these five files
  - [x] `ScanEndpoints`: `ScanServices` (one record for `SetExclusions`, `GetFolder`, `RemoveFolder`: all singletons
    but `CurrentAccess`); many-parameter functions of the server 62 -> 59
  - [x] `LogEndpoints`: `LogServices`, `LogFilter` (`q` … `tenant`); `before` (a `long`) and `limit` stay
    parameters after the record, so the query parameters keep their order in the OpenAPI document
  - [x] `ArchiveEndpoints`: `ArchiveServices` (`Create`, `Download`; the logger too)
  - [x] `FlashEndpoints`: `FlashLinkServices`, `FlashEntryServices` (a record of its own: the route runs on its
    token, without a session)
  - [x] `InstallationEndpoints`: `InstallationServices` (`Check`), `InstallationSaveServices` (`Save`): two records,
    so that `Check` resolves only what it took
  - [x] `TagEndpoints`: `TagServices` (`ChangeFolderDefaultTags`, `GetScopeTags`; the query values of
    `GetScopeTags` stay parameters: 5 with the record)
  - [x] `QuickLinkEndpoints`: `QuickLinkServices` (`Add`, `Remove`)
  - [x] `TaskEndpoints`: `TaskServices` (`Start`, `UpdateSchedule`)
  - [x] `TenantEndpoints`: `TenantServices` (`Create`, `Update`)
  - [x] `StreamingEndpoints`: `StreamingServices` (`Probe`, `Play`; the query values of `Play` stay parameters)
  - [x] `TrickplayEndpoints`: `TrickplayServices` (`Get`)
  - [x] `EpubEndpoints`: `EpubServices` (`GetEntry`)
  - [x] `MigrationEndpoints`: `MigrationBackupServices` (`CreateBackup`; runs without a session)
  - [x] `SetupEndpoints`: `SetupServices` (`CompleteSetup`; runs before anyone is signed in)
  - [x] `AccessEndpoints.UpdateGroup` (6): `AccessServices` (`accounts`, `current`); `tenant` stays last with its
    default
  - [x] `ExploreEndpoints.CatalogOf` (7, a private helper): `ExploredArchive` (full, canonical, format: what every
    call passes together); `ExploreServices` did not fit, one caller passes `static () => false` for `mayStart`
  - [x] `ChangeEndpoints.StreamAsync` (8, also 117 lines and nested 4): `ChangeFeedServices`; the events queued,
    filtered and written as text by `ChangeFeedQueue` (disposing it stops listening); tests of the per-caller limit
    and the headers added first
- [x] EF: `AccessDbContext.OnModelCreating`, `SfeDbContext.ConfigureTagging`: one `Configure<Area>` method per group
  of tables, order kept (not `IEntityTypeConfiguration` classes: the files already used methods); both models "No
  changes"
- [x] `AddSfeCore`, `AddSfeSecurity` (and `AddSfeAccess`, 109): one `Add<Area>` method per area, order kept;
  `AddSfeAccess` moved to `AccessServiceCollectionExtensions` (server-wide services; the file was 416 lines), the
  connection string read once (`ConnectionStringOf`)
- [x] `ArchiveExtractor.Extract` (2026-12-01): its paths pinned by tests first (reasons of entries in the way,
  folder count, a named pipe, refused names outside the chosen ones, times before 1980); the body is a nested
  `Extraction` (state in `init` properties, steps `Take`, `Write`, `PathOf`, `Copy`, `MakeFolder`), no longer long
  or deep. Its 10 parameters are left: fewer means changing the 26 test calls (an item of its own, below)
- [x] `ArchiveExtractor.Extract`'s 10 parameters (2026-12-01): an `ExtractRequest` record, its callbacks as optional
  init properties, the token a parameter; `FileJobs` and the tests build it
- [x] `EditableSettings.From`, `ApplyTo` (2026-12-01): a round-trip test first (every setting by reflection, bools and
  enums both ways); each section converts itself (`BrowseSettings.From` / `ApplyTo`…, as `Connections`, `Security`,
  `Mail` did), the models split by subject (`EditableSettingsModels`, `MediaSettingsModels`, `FileSettingsModels`,
  each under 400 lines); OpenAPI identical
- [x] `SettingsService.Validate` (2026-12-01; 305 lines): its whole answer pinned first (`SettingsValidationTests`,
  the answers in `SettingsValidation/*.txt`); the checks moved, in their order, into `SettingsValidation` and
  `ViewingChecks` (one method per group of settings) with `SettingErrors` keeping the first message of a key;
  `SettingsService.Validate` calls it (`SettingsService.cs` 1149 -> 840 lines). The "99-line lambda"
  (`SettingsService.cs:235`) is `SaveChangesAsync`, an item of its own below
- [x] `SettingsService.SaveChangesAsync` (129 lines; 2026-12-01): its refusals pinned first (`SettingChangeRefusalTests`:
  each message, the first of a key kept); its steps in `LevelChange` (`Of`, `Read`, `WriteOver`, `TenantRows`) and
  `SaveLayerAsync`
- [x] `Uploads.FinishAsync`, `StartAsync` (2026-12-01): pinned first; the finish in `Uploads.Finish.cs`; `AppendAsync`
  was already within limits
- [x] `SimilarVideoFinder.RunAsync` (139, nested 4) and `FindAsync` (70) (2026-12-01): steps, the groups in
  `SimilarVideoGroups`; pinned without ffmpeg by fake trickplay files (`SimilarVideoFinderTests`)
- [x] `TagService.AttachIndexDataAsync` (111) into `ItemIndexData`; the 83-line function at `TagService.cs:491` was
  `ChangeFileTagsAsync`, now in steps (2026-12-01; `TagService.cs` 710 -> 606)
- [x] `Trash.RestoreAsync`, `PurgeExpiredAsync`, `DeleteCachesLater`, `MoveInAsync` (2026-12-01): partial files by
  section (`Trash.Deleting.cs`, `.Restoring.cs`, `.Purging.cs`); rules and default tags kept and given back by one
  generic function each
- [x] `TrickplayService.GenerateAsync` (117) and `PassAsync` (61) (2026-12-01): steps, the ffmpeg command lines in
  `TrickplayArguments`; its constructor's 8 parameters left (its `OnChange` subscription can't move to a primary
  constructor without changing when it is made): phase 6's split
- [x] `ZipDirectory.Read` (108, nested 4) and `Locate` (77) (2026-12-01): pinned first (`ZipDirectoryTests`: each
  refusal, a stub before the zip, the extended timestamp); `EndRecord`, `CentralRecord` with its extra fields applied
  one by one; partials `ZipDirectory.Entries.cs` and `.Data.cs` (436 -> 152 lines)
- [x] `ZipWriter.AddFileAsync` (+ `AddCentral`, `WriteLocal` parameters) (2026-12-01): `EntryHeader` and `EntryData`;
  `FileHeader`, `StartEncryption`, `WriteDataAsync`, `PatchLocal`. Checked by zips byte for byte the same before and
  after (a probe test, not kept: every level, empty files, a folder, a Unicode name, unknown length, 70 000 entries)
- [x] `FileContent.OverwriteAsync`, `ReadPartAsync` (2026-12-01): the saving in `FileContent.Saving.cs`; an
  `OverwriteRequest` record (`EditedImages.SaveOverAsync` too, 7 parameters down to 4)
- [x] `InstallationSettings.Save` (2026-12-01): each value checked in its own method into a `SaveChecks` record,
  in the partial `InstallationSettings.Save.cs` (450 -> 313 lines)
- [ ] The rest of the server list (`measure.mjs --area server`), nested ones included; done so far:
  - [x] `DuplicateRemover.RemoveAsync`, `DuplicateFinder.FindAsync`, `VideoMatcher.FindPairs` (nested 4),
    `RelinkService.RunAsync` in steps, the relink candidates in `RelinkCandidates` (2026-12-01)
  - [x] `DirectoryIndexer.SynchronizeFilesAsync` (115, 7 parameters) and `IndexAsync` (nested 4): a parameter
    record, the files' part in the partial `DirectoryIndexer.Files.cs` (2026-12-01)
  - [x] `ScopeTagger.ChangeAsync` (70), `TaskHistory.LastRunsAsync` (nested 4; `TaskHistory.Run` in its own partial
    file), `ShardCacheLayout.Move` (nested 4: an upgrade step, same order and results) (2026-12-01)
  - [x] `FileOperations.CreateFileAsync`, `RenameAsync`, `MoveOnDiskAsync` (create in `FileOperations.Create.cs`),
    `PathMoves.MoveAsync`, `MoveIndexAsync` (caches in `PathMoves.Caches.cs`) (2026-12-01)
  - [x] `TextEndpoints.Save` (saving routes in `TextEndpoints.Saving.cs`), `EditorEndpoints.SaveOver`; OpenAPI
    identical (2026-12-01)
  - [x] `LibraryCopies.AfterAsync` (nesting; its 7 parameters and `FolderAsync`'s 6 wait for the `FileJobs` split),
    `TextCodec.Encode`, `Subtitles.FindVideo` (2026-12-01)
  - [x] `ExploreEndpoints` Extract, OpenEntryAsync, Search, GetText, List (`OpenCatalogAsync`, `EntryOpener`;
    partials `.Extract.cs`, `.Entries.cs`: 1085 -> 694 lines), `GetConfig`, `SignIn` (`SignInAttempt`,
    `SessionEndpoints.SignIn.cs`), `SetExclusions`; each pinned first, OpenAPI and routes identical (2026-12-01)
  - [x] `MigrationCoordinator.CheckAsync`, `BackupSources.WriteAsync`, `BackupWriter.WriteAsync` and
    `AddSqlServerAsync`, `AccessService.UpdateUserAsync` (`UserUpdate`, `AccessService.UpdateUser.cs`),
    `SetupService.CompleteAsync`, `LocalUserDirectory.ValidateAsync`, `RequestGuard.InvokeAsync` (`RefusalAsync`),
    `ServerFiles.Collect`, `AccessDbContext.ConfigureQuickLinks` (`ConfigureUserTables`,
    `AccessDbContext.UserTables.cs`; EF models unchanged) (2026-12-01)
  - [x] Epub `GetEntry`, Archive `Download`, Library `Shared`, `MapSystemEndpoints`, `AuditLogWorker.ExecuteAsync`;
    the long doc comment lines of 17 mail, security and access files (2026-12-01)
  - [x] `ScheduleCalculator.Next`/`NextRuns` (a `Recurrence` record), `TaskHistory.Run` (made from its started
    row) (2026-12-02)
  - [x] `VideoStreams.TryBegin` and `Lease` (`StreamStart`), `ScanCoordinator.RunAsync` (`ScanAsked`, the scan in
    `ScanAsync`), `LibraryBrowser.List` (`ListingOrder`), `ShareLinkEndpoints.ListTheirs`/`RevokeTheirs`
    (`ShareLinkServices`), `AccountResetEndpoints.ResetAsync` (`AccountResetServices`) (2026-12-02). Left:
    `FileSearchService.SearchAsync` (8), `ArchiveReader.ReadThrough` (7) / `OpenEntry`, `FolderRuleService.SetAsync`
    / `BeginMoveAsync`, `Archives.WalkAsync`, `ArchiveCatalog.FindIn`, `ZipWriter.AddFileAsync`,
    `SettingsService.WriteAsync` (wants a `SettingScope` through the settings API), constructors (`TrickplayService`,
    `ListingIndexer`, `ThumbnailService`)
  - [x] `ArchiveCatalog.Fill` (`CreateTables`, `WriteEntries`; `Build`/`BuildInMemory` take a `CatalogSource`: 7 -> 4
    and 6 -> 4 parameters), `Search` and `FindIn` in steps (`FindIn` keeps 6 parameters: `ExploreEndpoints` calls
    it), `SevenZipList.EncodedSize` (pinned to the byte first, `SevenZipListTests`) (2026-12-02)
- [x] Client (2026-12-01): `library-page.onKeydown` (81 -> 11), `openEpub` (`EpubReader`), `openPdf`, `openFlash`
  (`FlashFrame`), `trickplay-hover.attach` (`CardHover`), `search-explain.clausePhrase` (`parseGroup` and
  `item-menu.entries` were within limits); nested: `settings-form.save`, `listing.store.refresh`, `admin-search`,
  `archive-view.open`, `csv-table.columnsOf`; parameters: `crop.dragRect`, `json-tree.visit`
- [x] Client (2026-12-02): `uploads.add`/`upload` (pinned first; steps, the items in `upload-parts.ts`), the
  `viewer`'s menu computed (104, into `ViewerMenu`), `csv-view.onTableKeydown` (pinned first; 67 -> 22, the move in
  `csv-keys.ts`), `quick-links.targetEntries` (62 -> 3, in `QuickLinkMenu`): the client has no function over the
  limits left

### Phase 6: classes (one item each; its split written here before starting)

- [x] `FileJobs` (1190 lines, 16 dependencies; 2026-12-02; `RunAsync` pinned first: the target folder not found or
  read-only): `FileJobs` keeps `Start`, `RunAsync` in steps and `Dispose` (160 lines, 8 dependencies);
  `FileTransfers` (one item in steps, merges), `JobMoves`, `JobCopies`, `JobExtractions` + `ExtractedPlacing`,
  `JobCompressions` + `ZipPlacing`, `JobEndings` (what a job's end refreshes), `IndexPathLength`; records `JobItem`,
  `JobTarget`; the copied folders on `JobRun`; `PartialItems` registered once; `NoRoomException` in its file. Each
  logs as `FileJobs`. `LibraryCopies.AfterAsync` takes the `JobItem` (7 -> 3 parameters), `FolderAsync` a `FolderCopy` (6 -> 3)
- [x] `Trash` (15 deps; 2026-12-01): `Trash` keeps the deletes; `TrashListing`, `TrashRestorer`, `TrashPurge` (the
  purge task, `IDisposable`), `TrashStorage` (rows and folders), `TrashIndex`, `TrashFolderSettings`,
  `DeletedPreviews`, `TrashChanges`; each logs as `Trash`
- [x] `PathMoves` (14; 2026-12-01): the coordinator stays; `IndexRowMoves`, `LibraryPathMoves`, `AccountPathMoves`,
  `PreviewCacheMoves`, the `PathMove` record
- [x] `FileOperations` (11; 2026-12-01): creating stays; `FileRenames`, `FileDeletes`, `NewNameChecks`, `DiskMoves`
  (the retried move), `ExistingItem`
- [x] `RelinkService` (2026-12-01): its cached previews moved into `RelinkPreviews` (9 -> 8 dependencies)
- [x] `Uploads` (10; 2026-12-01): the sessions stay; `UploadChunks`, `UploadFinisher`, `UploadArrivals`, the gates in
  `UploadRecords`
- [ ] The 10 optional services in constructors: `Trash`, `PathMoves`, `FileOperations` done (2026-12-01: the
  container always had them; the tests' `CoreServices` registers them); the others with their folders' splits
- [x] `TrickplayService` (998 -> ~360 lines; 2026-12-01): `TrickplayCache` (folder, `info.json`, keys, deletes),
  `TrickplayGenerator` (ffmpeg runs), `TrickplayVideos` (folder walk), the pass loop in the partial
  `TrickplayService.Passes.cs`; new classes log as `TrickplayService`. Its constructor keeps 8 parameters (the
  `OnChange` subscription)
- [x] `TagService` (606 -> 306; 2026-12-01): `TagFileCounts` (the cache of files per tag), partials
  `TagService.Sidebar.cs` and `TagService.Files.cs` (they share the service's state)
- [x] `DirectoryIndexer` (583 -> 370; 2026-12-01): partials `DirectoryIndexer.Single.cs` and `.Folders.cs`
- [x] `TagEndpoints` (2026-12-01): the folder default tags' routes in `FolderDefaultTagEndpoints`,
  `ChangeFolderDefaultTags` in steps (its refusals pinned first); OpenAPI identical
- [x] `ArchiveCatalog` (958 -> 368), `ArchiveReader` (619 -> 297), `Archives` (607 -> 249), `SettingsService`
  (746 -> 375), `LibraryBrowser` (490 -> 344), `KeepAliveService` (418 -> 317) (2026-12-02): partial files by
  subject (one class each: they share state or one database); the commit messages say what moved where
- [x] `AccessService` (808 -> 141; 2026-12-02): partials `.Tenants.cs`, `.Accounts.cs`, `.Groups.cs` (one class
  still: 70 callers; services of its own would be a design change); `RightCatalog` (655 -> 79; every right pinned
  in order first, `RightCatalogTests`): one internal class per area, `RightBuilders`; `LibraryEndpoints` (567 ->
  126): `BrowseEndpoints`, `FileLinkEndpoints`; `AccessEndpoints`: `AccessUserEndpoints`, `AccessGroupEndpoints`
  (OpenAPI and routes identical)
- [x] The other server files over 400 lines (2026-12-02): `FileEndpoints` (858 -> 391: `.Jobs.cs`, `.Trash.cs`),
  `ExploreEndpoints` (694 -> 335: `.Search.cs`, `.Unlock.cs`, `.Catalogs.cs`), `SessionEndpoints` (402 -> 271:
  `.Recovery.cs`), `ZipWriter` (517 -> 273: `.Records.cs`, `.Streams.cs`); OpenAPI and routes identical. The types of
  8 security and access files into their own files (`SplitTypes`)
- [x] Client `LibraryPageComponent` (13 -> 8: `LibraryPageKeys`, `ListingNavigation`), `ViewerComponent` (12 -> 8:
  `ViewerMenu`), `MainMenuComponent` (11 -> 8: `SessionActions`), `FolderMenu` (9 -> 8: `FolderLinkMenu`),
  `QuickLinksComponent` (10 -> 6: `QuickLinkMenu`) (2026-12-02); `ItemMenu` was within limits
- [ ] Client files over 400 lines: `archive-view`, `video-player`, `admin-page`, `context-menu`, ~~`settings-schema`~~ (split in `settings/tabs/`, 2026-11-21),
  `json-view`, `listing.store`, `settings-form.service`, `csv-view`, `api.service`, `image-editor`, `subtitles-view`,
  `text-view`, `uploads`, `scope-tags` (one item each when started)

### Phase 7: rules no tool measures

- [ ] `catch (Exception)` reviewed by folder (narrowing = a fix commit with its test): `Files`, `Transfers`, `Sync`
  done (2026-12-02: none narrowed; best-effort catches moved into `Try…` methods); `Connections`, `Mail`, `Tasks`,
  `Logs` reviewed, none to narrow, their logged catches still to move into `Try…` methods
- [ ] Doc comments on public members and exported functions, by folder: `Core/Files` (`Compression` aside),
  `Transfers`, `Sync` done (2026-12-02; `dotnet build src/Sfe.Core/Sfe.Core.csproj --no-incremental
  -p:GenerateDocumentationFile=true` lists the CS1591 left), then the rest (many `<inheritdoc/>`)
- [ ] Section banners gone with their splits (check what's left)
- [ ] Client: `)!` assertions, `any`, member order, `protected`/`readonly`, return types
- [ ] Async: suffixes and `CancellationToken`: the parameters named `token` renamed `cancellationToken` in `src`
  (107, 2026-12-02); suffixes to check
- [x] Server test files over 800 lines split (2026-12-01): `ApiTests` into 7 classes by subject and `AccessTests`
  into 4 (`SignInRouteTests`, `SessionRouteTests`, `RightsRouteTests`; each with its own fixture, as the route test
  classes are written); `TaggingTests` and `SearchCombinationTests` into 4 partial files each (one fixture whose
  fields the bodies use); names and bodies unchanged, same `--list-tests`
- [x] Test files over 800 lines left (2026-12-01): `ExploreRouteTests` into 4 partial files; `admin-page.spec.ts`
  into 4 specs, `items.spec.ts` into 6, `access.spec.ts` by component into 4; same 1696 tests by name
  (`agents/tools/readability/split-test-class/`)
- [ ] `reader.css` split; repeated CSS values as custom properties

### Phase 8: checks

- [ ] ESLint in `src/Sfe.Web` (warnings), `npm run lint`
- [ ] ESLint rules made errors
- [ ] `EnforceCodeStyleInBuild`; CA1502/CA1505/CA1506 as warnings
- [ ] CI workflow on `edge` and pull requests
- [ ] Notes moved into [readability](readability.md), plan deleted, index line and links removed (after phase 9)

### Phase 9: folders and namespaces (after phase 6; before phase 8's last item)

Folders holding too many files are grouped into subfolders by subject, and each moved file's namespace follows its
folder. One folder per item; its grouping is written here before starting.

- [ ] Tool: `agents/tools/readability/move-to-folder.mjs` (`git mv`, namespace line, `using`s of the files that use
  the moved types); `dotnet_style_namespace_match_folder` / IDE0130 made a warning once the moves are done
- [ ] Log categories of moved classes kept for users' `Logging` keys (`LegacyLogCategories` maps old full names to
  new ones), with its test, before the first move
- [ ] `src/Sfe.Api/Endpoints` (196 files)
- [ ] `src/Sfe.Core/Files` (79)
- [ ] `src/Sfe.Core/Access` (78)
- [ ] `src/Sfe.Api/Security` (71)
- [ ] `src/Sfe.Core/Connections` (64), `Connections/Indexing` (53)
- [ ] `src/Sfe.Core/Options` (48)
- [ ] `src/Sfe.Core/Files/Compression` (35), `Transfers` (33), `Sync` (33), `Settings` (26)
- [ ] `tests/Sfe.Tests` (249 files at its root): by area, mirroring `src/`
- [ ] Client: `app/files` (69), `app/core` (44), `app/account` (26)
- [ ] Notes: `source-layout`, the `Code` columns of `AGENTS.md`'s index and the feature notes name the new folders

## Rules for every step

These repeat nothing of [readability › Refactoring existing code](readability.md#refactoring-existing-code); they add
what applies to this plan.

- **One commit per kind of change and per area**, message `claude: refactoring: <what>` (e.g.
  `claude: refactoring: long lines of Sfe.Core/Files`). No `CHANGELOG.md` line, no version bump: nothing a user sees
  changes ([versioning-and-changelog](versioning-and-changelog.md)).
- **Before and after each commit:** `dotnet test` and `npm test` pass (client-only commits: `npm test` only);
  `dotnet csharpier check .`, `dotnet format style` and `dotnet format analyzers` with `--verify-no-changes
  --severity warn` pass (from phase 2 on; before it, `dotnet format --verify-no-changes`);
  `measure.mjs --check` passes, then `--write-baseline` locks in what improved (`baseline.json` in the commit);
  `references.mjs` before and after compares equal for the phases that name it.
- **Tests do not change** except: a spec that reached into a moved private member, phase 1's analyzer fixes in tests,
  and the long lines and file splits of test files themselves (phases 2 and 7), in commits that touch only tests.
- **One file or one class at a time** for phases 5 and 6, merged quickly: big files are also the ones features
  change, and a long-lived refactoring branch will conflict.
- **Feature work meanwhile:** a file touched for a feature is brought to the rules first, in its own commit
  ([readability](readability.md#refactoring-existing-code)); a file being refactored is not changed for a feature in
  the same commit.
- Each finished phase updates the "Now over" column of [readability › Sizes](readability.md#sizes) and the table
  above.

## Phase 0: safety net (1–2 commits, before any code moves)

1. **`.git-blame-ignore-revs`** at the root (empty, with a comment line), and in
   [commands](../environment/commands.md): `git config blame.ignoreRevsFile .git-blame-ignore-revs`. Mechanical
   commits (phases 1–4) add their hash there in a following commit.
2. **A ratchet in `measure.mjs`:** `--check` exits 1 when a file is worse than in the committed baseline
   (`agents/tools/readability/baseline.json`), `--write-baseline` rewrites it. This makes "new code follows the
   rules now" checkable during the months the debt remains; each commit that pays debt off lowers the baseline.
   How to use both: the tool's [README](../../tools/readability/README.md).
3. **Reference outputs to compare against:** `references.mjs <temp folder>` writes them, `git diff --no-index`
   compares two runs:
   - the OpenAPI document, through `OpenApiExportTests` (it writes the document when `SFE_OPENAPI_OUT` names a
     file; the running app would need a setup and a session): phases 3 and 5, moved records and `[AsParameters]`,
     must leave it identical;
   - the EF model: `dotnet ef migrations has-pending-model-changes` for `SfeDbContext` and `AccessDbContext` must
     say "No changes" after every commit that touches `Data/` (phase 5 splits `OnModelCreating`);
   - the client build's files and sizes, as a check that template moves add nothing (phase 4).

## Phase 1: formatting (3 commits)

1. `dotnet format Sfe.slnx --severity warn` over `src/`: braces, whitespace, unused usings, import order, charset,
   private field names (`_` prefix: `ArchiveCatalog`, `ArchiveReader`, `BoundedStreams`) and PascalCase local
   constants (`Trash.batchSize`, `Ffmpeg.prefix`). Review the diff for renames: none may touch a public member, a
   JSON name or a log template. Add the hash to `.git-blame-ignore-revs`.
2. The same over `tests/`, plus by hand: the 13 MSTEST0037 asserts (`Assert.HasCount`, `Assert.DoesNotContain`…), the
   6 CA1416 in `SecretFilesTests` (`[SupportedOSPlatform("linux")]` / `OperatingSystem.IsWindows()` guard as the test
   already behaves), `TextRouteTests._tenant` (IDE0052), `TrashTests` readonly field.
3. From then on `dotnet format --verify-no-changes --severity warn` passes; it joins the checks of every later commit.

Traps met:

- `dotnet format` cannot fix IDE1006 ("NamingStyleCodeFixProvider doesn't support Fix All in Solution"), nor the
  braces of an `if`/`else` chain where one branch already has them: both by hand. Renaming a field to `_name` by
  text: keep `this.name = name` constructor parameters, and string literals equal to the name (`"folders"` in
  `ArchiveCatalog`).
- `dotnet format` applies the MSTEST0037 fixes itself, two of them not compiling: `Assert.EndsWith('\n', …)` (takes
  a string) and `Assert.HasCount(long, …)` (takes an int; `AreEqual(size, array.LongLength)` instead), and
  `Assert.AreEqual(0, enumValue)` (needs `(FileAttributes)0`); `dotnet format` itself still reports nothing then:
  build the tests. The CA1416 guard `if (OperatingSystem.IsWindows()) Assert.Inconclusive(…)` needs a `return;`
  after it for the analyzer.
- A local constant renamed by text: leave the content of raw string literals (`"""`) alone (test data such as
  `Video: h264 (High)` that a `Replace` looks for), and rename inside interpolations (`$"at {depth}"`).
- Added braces lengthen files and functions: `measure.mjs --check` fails for them; `--write-baseline` accepts it in
  this phase only.
- `references.mjs` fails when another `dotnet` build runs at the same time: run it alone.
- `dotnet test` takes about 9 minutes (1550 tests): see [long-runs](../environment/long-runs.md).

## Phase 2: long lines (formatters, then by hand)

The formatters break code at 120 columns by its structure; their layout is the rule from then on
([readability › Lines](readability.md#lines)). CSharpier proves each file's syntax tree unchanged; Prettier keeps
string contents. What they cannot break is done by hand, by area, worst first (`measure.mjs --area <area> --top 200`).

- **C#:** `dotnet csharpier format <folder>`, then `dotnet format style Sfe.slnx --severity warn --include <folder>`
  (statements CSharpier wrapped need braces: `when_multiline`), then CSharpier again, until both are quiet (two
  rounds on `src/`).
- **Comments:** `node agents/tools/readability/rewrap-comments.mjs <folder>`; a diff read through, a second run
  changes nothing.
- **Strings keep their exact text.** A raw string literal (`"""`) or a template literal spread over lines adds the
  line breaks and keeps the indentation rules of the language: for user texts, log templates, OpenAPI descriptions
  (`WithDescription`, `WithSummary`) and SQL compared in tests, prefer concatenation (`"…" +` on each line) or a
  named constant. A test asserting the text, or the OpenAPI diff, catches a slip.
- Data tables (`settings-schema.ts`, the icon sprite's paths): one entry per block; an SVG path too long for one line
  becomes a named constant, its content unchanged.
- Inline templates are left to phase 4 (moved to `.html`, then tidied by hand): Prettier's template formatting
  changes text nodes (`13 B` became ` 13 B` in the DOM, 19 specs failed), so `embeddedLanguageFormatting` is
  `off`, and `.html` files use `htmlWhitespaceSensitivity: strict`.

Traps met:

- `dotnet format` (plain, or `whitespace`) and CSharpier disagree on continuation indents (raw strings, wrapped
  arguments): IDE0055 is `none` in `.editorconfig`, and the checks are `style` + `analyzers` + `csharpier check`.
- CSharpier re-indents the content of raw string literals with their closing `"""`: the value is unchanged (the
  OpenAPI document compared identical).
- CSharpier over `src/`: 187 files, +15389 / -4422 lines (about 2700 short lines re-laid out too); 224 code lines and
  621 comment lines still over 120 after it.
- `measure.mjs` read C# headers up to the line at the brace's indent: CSharpier's `)` on its own line hid every
  method with parameters one per line (functions with > 5 parameters fell from 121 to 3). Fixed before the
  baseline; compare `--json` counts before and after a layout change.
- `ApiTests.EverySettingOfTheClientsSettingsDialogExists` reads `settings-schema.ts` with a regex written for its
  old one-line entries: Prettier's one property per line broke it (fixed to allow any whitespace and either quote;
  still 104 of 105 keys, as before). A server test can read client sources: run `dotnet test` after a client
  reformat too.
- Prettier is not always stable in one pass (two specs changed on a second `--write`): run `format:check` after.
- The server's last 7 long lines by hand: SQL column lists broken at commas, two helpers named for long
  interpolation holes (`FileJobs.Done`, `More`; `BackupSources.SqlServerDatabaseName`), an ffmpeg filter split. Left:
  one `<see cref>` naming an overload with its full signature (`SettingsService`).
- `split-strings-ts.mjs` first split strings inside a template's `${…}` word by word (`' (the ' + 'version ' + …`):
  the template's line stays long, so the inner literal was picked again and again. It now leaves literals inside a
  hole; redone in a second commit.
- awk's `length` counts bytes, so lines with `…` or `→` look long to it: measure with Node (`measure.mjs`).

## Phase 3: one type per file (server) and `models.ts` by area (client)

**Server, about 30 commits, one per folder.** Move each top-level type into `<Type>.cs` in the same folder and the
**same namespace** (entity and options namespaces are named by EF snapshots and configuration binding). Allowed groups,
under 400 lines each: `<Area>Contracts.cs` for the requests and answers of one endpoints file (next to it:
`FileEndpoints.cs` keeps the routes, `FileContracts.cs` its 12 records), `<Area>Models.cs` for small data types of one
contract. Worklist from `measure.mjs` ("files with several types", 106), with the known large ones:

| File | Types | Becomes |
|---|---|---|
| `Options/SfeOptions.cs` (805 lines) | 32 | one file per options section (`PlayerOptions.cs`, …); `SfeOptions.cs` keeps the root |
| `Settings/EditableSettings.cs` | 24 | the class alone; its records in `EditableSettingsModels.cs` (split if > 400) |
| `Tagging/TagModels.cs` | 21 | stays a models file if under 400 lines, else by sub-area (tags, groups, scope) |
| `Tasks/TaskModels.cs`, `Access/AccessModels.cs`, `Library/LibraryModels.cs` | 14, 10, 9 | same rule |
| `Endpoints/*Endpoints.cs` (File 13, Explore 10, Session 10, Config 9, Text 8…) | | routes + `<Area>Contracts.cs` |
| `Files/FileJobs.cs` | 10 | enums and records into their files now; the class itself waits for phase 6 |

Check: the OpenAPI document is identical (schema names come from type names, not files).

**Client, 1 + about 15 commits.** `core/models.ts` (1465 lines, 175 exports, imported by 152 files):

1. Move each group of types next to the feature that owns it (`files/file.models.ts`, `tags/tag.models.ts`,
   `access/access.models.ts`…; a type used by several areas stays in `core/`), each file under 400 lines;
   `core/models.ts` becomes `export * from` lines only. One commit.
2. Then, area by area, importers take the type from its new file; when none is left, the re-exports go.

Traps met:

- `SplitTypes.cs` (Roslyn) moved 369 server types in 6 commits; OpenAPI and EF models identical after each.
  `measure.mjs` counts an `…Contracts.cs`/`…Models.cs` within 400 lines as an allowed group.
- `npm test` from Git Bash after `cd /c/workspace/…` fails every suite ("Vitest failed to find the runner"):
  `cd C:/workspace/…` ([testing-client](testing-client.md)).

## Phase 4: templates (about 60 commits, small)

1. **Move** each of the 56 inline templates over 40 lines into `name.component.html` (`templateUrl`), one commit per
   folder. Traps: escapes of the TypeScript literal (`` \` ``, `\\`, `\$`) must be unescaped in the `.html`; the
   unit-test builder (`@angular/build:unit-test`) resolves `templateUrl` itself, nothing to add in specs. The DOM is
   unchanged: the e2e quick set and `npm test` pass without change.
2. **Tidy** the moved templates, one component per commit, worst first (`admin-page` 298 lines, `archive-view`,
   `space-detail`, `setup-page`, `account-editor`…): long tags one attribute per line in the documented order;
   expressions with string building or long `?:` become `computed()` (named as the value); handlers become one call.
   A `computed()` replacing an expression gets a spec when the expression had none.

Traps met:

- Angular (`preserveWhitespaces: false`) collapses a run of **two or more** whitespace characters in text into one
  space, but keeps a lone newline: text that meets a line at column 0 after dedenting, or a wrapped text line at
  indentation 0, compiled to `\n` instead of a space. Equal build sizes did not show it (same length); the content
  hashes of `references.mjs` did. Both tools keep at least two spaces there now.
- An apostrophe in an HTML comment (`level's`) read as an open quote stopped the breaker for the rest of the file:
  it reads `<!-- -->` as a comment now.
- Prettier on `.html`: with `htmlWhitespaceSensitivity: css` it changes text nodes (specs failed); with `strict` it
  keeps them but writes `>Edit space</button\n>`: not used for templates.
- A tag over several lines is joined before being broken, never across a line break inside a quoted value (a
  static attribute would get a space for its newline).

## Phase 5: long, deep and many-parameter functions (one function per commit)

Each: read its tests first; if the function's paths are not covered, add the tests that pin them **in a commit
before** the refactoring. Then extract named steps, guard clauses, parameter objects.

- **Route maps** (`MapFileEndpoints` 144 lines, `MapTagEndpoints`, `MapExploreEndpoints`, `MapLibraryEndpoints`):
  one `Map<SubGroup>` per sub-group, descriptions as constants by their handler ([api-routes](api-routes.md)).
  OpenAPI diff identical.
- **Handlers with more than 5 parameters** (119, mostly `Endpoints/`: `ExploreEndpoints.List` and `.Search` take 16):
  an `[AsParameters]` record per handler group. Check binding: property names keep the query names (binding is
  case-insensitive, but the OpenAPI document shows the declared name), optional values stay nullable with the same
  defaults, services stay `[FromServices]`. The route tests cover the wire; the OpenAPI diff covers the document.
- **EF configuration** (`AccessDbContext.OnModelCreating` 173 lines, `SfeDbContext.ConfigureTagging` 98):
  `IEntityTypeConfiguration<T>` classes or one `Configure<Entity>` method each; `has-pending-model-changes` must
  say no changes for both contexts, and no migration is added.
- **Core functions**, worst first: `ArchiveExtractor.Extract` (143), `FileJobs.ExtractAsync` (138) and
  `CompressAsync` (101) (with phase 6's split of `FileJobs` if it comes first), `EditableSettings.From` (125) and
  `ApplyTo` (90), `SettingsService.Validate` (109), `Uploads.FinishAsync` (105, nested 5),
  `ChangeEndpoints.StreamAsync`, `SimilarVideoFinder.RunAsync`, `TagService.AttachIndexDataAsync`,
  `Trash.RestoreAsync`, then the rest of the list.
- **DI registrations** (`AddSfeCore` 89, `AddSfeSecurity` 82): one `Add<Area>` per area, registration order kept (a
  later registration of the same service wins).
- **Client** (7 + 7): `item-menu.entries` (118) into one builder per group of entries, `openEpub`, `openPdf`,
  `trickplay-hover.attach`, `search-explain.parseGroup`, `library-page.onKeydown` (delegating to named methods),
  `flash-player`; nested: `settings-form.save`, `uploads.add`/`upload`, `listing.store.refresh`. Pure pieces become
  exported functions with their own spec.

## Phase 6: classes too large or with too many dependencies (one class per change)

The only phase that changes the design. Each class gets, in its commit message, the list of what moves where, and
the new classes are registered where the old one was (per library container or root:
[tenants](../architecture/tenants.md)).

| Class | Now | Split into (to be confirmed when reading it) |
|---|---|---|
| `FileJobs` | 1111 lines, 17 deps | job list and state, move, copy, extract, compress (five classes, as the rules say) |
| `Trash` | 712 lines, 15 deps | moving to the trash, restoring, purging, the trash listing |
| `PathMoves` | 12 deps | one mover per kind of stored path (index, settings, schedules, quick links, caches) |
| `FileOperations` | 11 deps | create/rename, move on disk, deletes |
| `RelinkService`, `Uploads` | 9 deps each | by step (`Uploads`: sessions, chunks, finishing) |
| `TrickplayService` (939), `ArchiveCatalog` (817), `SettingsService` (732), `AccessService` (663), `TagService` (631), `DirectoryIndexer`, `ArchiveReader`, … | over 400 lines | by responsibility, after phase 5 has named their steps |
| client `LibraryPageComponent` (13 injects), `ItemMenu`, `ViewerComponent` (12), `MainMenuComponent`, `FolderMenu`, `QuickLinksComponent` | > 8 deps | logic into services and plain functions, the component showing and forwarding |
| client `archive-view` (928), `video-player` (863), `viewer`, `admin-page`, `context-menu`, `json-view`, `csv-view`, … | over 400 lines | same |

- The 10 optional services in constructors go here: the class needs the service, or the part using it moves to
  another class ([readability › C#](readability.md#c)); tests build objects through their helpers.
- Public behaviour, routes and DI lifetimes stay; tests that construct the class directly may change only in how they
  build it (helpers in `tests/Sfe.Tests/Infrastructure/`).

## Phase 7: the rules no tool measures (by area, alongside phases 5–6)

- **`catch (Exception)`** (162): narrow to the types handled, or keep at a job's edge, logged, in a `Try…` method.
  Each change that alters which errors are caught is a **behaviour change**: it goes in a fix commit with a test, not
  in a refactoring.
- **Doc comments** on every public type and member and exported function; first sentence plain.
- **Section banners** (79): each section is a candidate file; remove the banner when its file is split.
- **Client:** `)!` assertions (105) narrowed once, the 3 `any` to `unknown`, member order, `protected`/`readonly`,
  return types of exported functions.
- **Async:** `Async` suffix, `CancellationToken cancellationToken` last and passed on, or a comment saying why not.
- **Tests:** files over 800 lines split by what they test (`TaggingTests`, `ApiTests`, `AccessTests`,
  `SearchCombinationTests`, `items.spec.ts`, `admin-page.spec.ts`); `access.spec.ts` by component.
- **Styles:** `reader.css` (869) split by part of the reader; repeated values into custom properties.

## Phase 8: the checks run by themselves

1. **Client lint:** `angular-eslint` + `typescript-eslint` in `src/Sfe.Web` (`npm run lint`), rules
   `max-len` 120, `max-lines` 400 (specs 800), `max-lines-per-function` 60, `max-depth` 3, `max-params` 5,
   `complexity` 25, `@typescript-eslint/no-explicit-any`, `@typescript-eslint/no-non-null-assertion` (warn),
   `@angular-eslint/template/*` (no complex expressions, one statement per handler). Started as warnings, made
   errors once clean.
2. **Server build:** `EnforceCodeStyleInBuild` in `Directory.Build.props`, so the `.editorconfig` warnings show in
   `dotnet build`; CA1502/CA1505/CA1506 raised from suggestion to warning once phase 6 is done.
3. **CI** (`.github/workflows/`, a workflow on pushes to `edge` and pull requests): `dotnet csharpier check .`,
   `dotnet format style` and `dotnet format analyzers` with `--verify-no-changes --severity warn`,
   `npm run format:check`, `npm run lint`, `node agents/tools/readability/measure.mjs --check`.
4. Move what stays true into [readability](readability.md) (the checks, the traps of phases 2–5), set its "Now
   over" column to 0 or remove it, delete this plan, its line in `AGENTS.md` and the links to it
   (`node agents/tools/docs-screenshots/check-links.mjs`).

## Phase 9: folders and namespaces (one folder per change)

Many files side by side in one folder (`Sfe.Core/Access`: 78, `Sfe.Api/Endpoints`: 196) make a folder hard to
scan. Each such folder gets subfolders by subject, and a moved C# file's namespace names its new folder
(`Otools.Net.Sfe.Core.Access.Tokens`).

- **When:** after phase 6 for the folder (the class splits decide the groups and add files) and while no other work
  edits it: a move conflicts with every open change in that folder. Before phase 8's last item, so IDE0130 can
  check what was moved.
- **Which folders:** about 20 files or more, counting `.cs` (or `.ts` with its `.html`, `.css` and spec as one
  item); generated code stays as it is (`Sfe.Client/Generated`, `Migrations`, `AccessMigrations`).
- **Groups:** by subject, as a reader looks for it (`Access/Users`, `Access/Tokens`, `Access/Directories`…), each
  with at least 3 files; a file used by every group stays at the folder's root. The grouping is written in the plan
  before the move, as phase 6's splits are.
- **One commit per folder, nothing else in it:** `git mv` only, so `git log --follow` and blame keep the history;
  namespace lines and `using`s changed by the tool, `dotnet format` for the order of `using`s.
- **Namespaces and what reads them:**
  - Log categories of `ILogger<T>` are the type's full name: a user's `Logging` key naming a moved class (or its
    old namespace with the class) would stop applying. `LegacyLogCategories` (which already maps `Sfe…` to
    `Otools.Net.Sfe…`) maps each moved type's old full name to the new one; keys naming a folder's namespace still
    cover its subfolders. Categories given by hand (`"Sfe.Api.Problems"`…) don't change.
  - Nothing may store a type's full name (a discriminator, a JSON `$type`, a task or setting key): checked per
    folder with a search for `FullName`, `AssemblyQualifiedName`, `GetType()`, `nameof` in stored values.
  - EF: `dotnet ef migrations has-pending-model-changes` says no changes for both contexts (the snapshots name the
    old types until the next migration; that is history, not read at run time).
  - OpenAPI: schema names are the type names without namespace; `references.mjs` must stay identical
    (openapi, routes, ef, client).
  - `Sfe.Client` is a published package: its namespaces are its public API and stay (a change there is a major
    version), so only its internal files move.
  - Tests: classes moved into `tests/Sfe.Tests/<Area>/` get `Otools.Net.Sfe.Tests.<Area>`; `--filter
    FullyQualifiedName~ClassName` still finds them.
- **Client:** imports rewritten by the tool, lazy routes (`loadComponent`/`loadChildren` paths), a component's
  `.html`, `.css` and spec move with it; the translation source file (`extract.mjs --check`, it records source
  files) and any baseline keyed by path (`measure.mjs` baseline, the template-texts count) rewritten in the same
  commit; client build identical apart from chunk names.
- **Checks per folder:** the build, the three format checks, `measure.mjs --write-baseline` (paths change, numbers
  don't: `--check` before writing shows only moved files), `references.mjs` identical, the full .NET suite (tests
  find types by reflection) and `npm test` for client moves, `check-links.mjs` (notes name the moved files).

## Order and size

Phases 0–1 are a day and unblock everything. Phases 2–4 are mechanical and can be done in any order area by area;
phase 3 before 6 on the server (a class is easier to split once its records have left the file). Phases 5 and 6
interleave per class: name the steps (5), then split by what the steps share (6). Phase 7 goes with whichever phase
touches the file. Phase 8.1 can start as soon as phase 4 is done for the client, with the rules as warnings. Phase 9 follows phase 6 folder by folder, when no other work is open in the
folder; the plan is deleted after it.

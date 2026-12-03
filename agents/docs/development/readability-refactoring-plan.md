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
[readability](readability.md) allows), the formatters' checks pass (see "Rules for every step"), and phase 8's checks
run in CI so the numbers stay at 0.

## Progress

The work is spread over many sessions. **A session takes the first unticked items in order** (within a phase, items
may be taken in any order), reads the phase's section below, and ticks each item **in the commit that does it**,
with what's worth knowing in a few words after it (a trap met, a hash for `.git-blame-ignore-revs`). An item found
too big is split into sub-items here before starting it. A new trap found on the way goes in the phase's section.

### Phases 0–4 (done)

Compacted on 2026-12-02: their items and how each was done are in this file's history
(`git show 09791ab5:agents/docs/development/readability-refactoring-plan.md`); the tools they left are in the
[README](../../tools/readability/README.md), what is still worth knowing under
[readability](readability.md#traps-met-while-refactoring).

- [x] **Phase 0, safety net** (2026-11-12): `.git-blame-ignore-revs`, `measure.mjs --check` / `--write-baseline`
  with `baseline.json`, reference outputs (`references.mjs`: OpenAPI, EF models, client build)
- [x] **Phase 1, formatting** (2026-11-12): `dotnet format` over `src/` and `tests/` (`40efee5`, `1d14721`)
- [x] **Phase 2, long lines** (2026-11-12): CSharpier 1.4.0 and Prettier 3.10.1 over the whole repository, comments
  rewrapped, long strings split; what was left by hand
- [x] **Phase 3, one type per file** (2026-11-13): C# files with several types 106 -> 0 (`SplitTypes.cs`);
  `core/models.ts` split by area (`split-models.mjs`)
- [x] **Phase 4, templates** (2026-12-01): inline templates over 40 lines moved to `.html` (`move-templates.mjs`),
  long tags broken (`break-template-lines.mjs`), the rest by hand; template and client `.ts` lines over 120 at 0,
  no template over 400 lines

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
- [x] `SettingsService.SaveChangesAsync` (129 lines; 2026-12-01): its refusals pinned first
  (`SettingChangeRefusalTests`: each message, the first of a key kept); its steps in `LevelChange` (`Of`, `Read`,
  `WriteOver`, `TenantRows`) and `SaveLayerAsync`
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
- [x] The rest of the server list (`measure.mjs --area server`), nested ones included; done:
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
  - [x] `FileSearchService.SearchAsync` (8 -> 2: a `SearchAsk` record, `Order` a `ListingOrder`; pinned first:
    a folder outside the library), `FolderRuleService.SetAsync` / `CheckAsync` (a `FolderRuleUpdate`, 6 -> 4) and
    `BeginMoveAsync` / `CompareMoveAsync` (a `FolderMove`, 6 -> 5) (2026-12-02). The `ListingIndexer` and
    `ThumbnailService` constructors (6 singletons each, under 8 dependencies) are left: a record of services would
    only hide them
  - [x] `ArchiveReader.OpenEntry` (6 -> 5: `EntryLimits`) and `ReadThrough` (7 -> 5: `ArchivePass`; its progress
    pinned first, every format), `Archives.WalkAsync` and its `Writer` (6 -> 4: a private `ZipWalk`, one exclusion
    check; pinned first: the zip being written left out), `ArchiveCatalog.FindIn` (6 -> 4: `PageBounds`; OpenAPI and
    routes identical), `ZipWriter.AddFileAsync` (6 -> 4: `ZipEntrySource`; 11 zips the same by SHA-256 before and
    after, the probe in no commit) (2026-12-02)
  - [x] `SettingsService.WriteAsync` (6 -> 4: an internal `SettingScope` record struct built in `SaveAsync`),
    `Archives.CompressAsync` (7 -> 5: optional `Read` and `Written` callbacks in `CompressOptions`; `CompressTarget`
    5 -> 3) (2026-12-02)
  - [x] `measure.mjs` counts expression-bodied methods (`Name(…) =>` up to the `;` closing its brackets;
    2026-12-02): 3 more with over 5 parameters found, items below
  - [x] `RightBuilders.Tenant` (9 -> 4: `RightGrant` with a named `GuestAllowed`, `RightTexts`; the 50 calls
    rewritten by script, `RightCatalogTests` pins the order and fields), `GoogleOAuth.ExchangeCodeAsync` (6 -> 4:
    `GoogleCodeReturn`), `ScanCoordinator.Describe` (6 ints -> `ScanCounts`, pinned first by `ScanDescriptionTests`)
    (2026-12-02)
  - [x] Left on purpose (2026-12-02): the public settings API (`GetAsync`, `SaveAsync`, `SaveChangesAsync`,
    `ResetAsync`: level, tenantId, userId) keeps its parameters: none is over 5, and `SettingScope` made public
    would change about 30 test calls for nothing measured. The constructors of `TrickplayService` (8),
    `ListingIndexer`, `ThumbnailService` (6 singletons each) are kept (see the handover's "Open work left on
    purpose"): phase 5 is done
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
  logs as `FileJobs`. `LibraryCopies.AfterAsync` takes the `JobItem` (7 -> 3 parameters), `FolderAsync` a `FolderCopy`
  (6 -> 3)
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
- [x] The 10 optional services in constructors: `Trash`, `PathMoves`, `FileOperations` done (2026-12-01: the
  container always had them; the tests' `CoreServices` registers them); the others with their folders' splits
  - [x] `JobCompressions` (`Archives`, `ArchiveBuildGate`; 2026-12-02): always registered by `AddSfeCore`, now
    required; its "not available on this server" refusal could never be given and is gone
  - [x] `JobMoves` (`FolderRuleService`; 2026-12-02): as `FileRenames`, the library's container always has it
  - [x] `SettingsService`'s `TenantBinding` (2026-12-02): `AddSfeCore` always registers it, now required
  - [x] `ConnectionIndexes` and `ConnectionIndexUpdates` (`ConnectionIndexSources`), `SettingsService`
    (`SettingLayers`) (2026-12-02): `CoreServices` first registers a slice of `AddSfeAccess` (`SettingLayers`, the
    services of `ConnectionIndexSources`, `FakeProtector`) and adds the accounts' tables with the first library's
    row (`a071a50d`; two `SettingsTests` follow the levels: trickplay folders are a library's setting, a blank data
    server follows the configuration). Then required; gone with the null case: `ConnectionIndexes.IsAvailable`
    (the task was never "unavailable" on a server), `SettingsService`'s whole-file saves and its `IOptionsMonitor`,
    `SettingsStore.Apply` / `SaveAsync`, `AddSfeCore`'s `GetService` fallbacks
  - [x] `RemoteTransferEndpoint` (`ConnectionChanges`, `RemoteFileTags`; 2026-12-02): required (`TransferOpening`
    always passed both); the tests build it with `TestRemoteEndpoints.Open` (the tags of a `CoreServices` library,
    changes told to nobody); `RemoteTransferEndpointTests` got a `TestLibrary`
  - `WebDavStorage`'s `NextcloudPreviews` stays optional: plain WebDAV has no previews (a provider's capability,
    not a service of the container)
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
- [x] Client files over 400 lines: `archive-view`, `video-player`, `admin-page`, `context-menu`, ~~`settings-schema`~~
  (split in `settings/tabs/`, 2026-11-21), `json-view`, `listing.store`, `settings-form.service`, `csv-view`,
  `api.service`, `image-editor`, `subtitles-view`, `text-view`, `uploads`, `scope-tags` (one item each when started)
  - [x] `archive-view` (878 -> 389; 2026-12-02): `ArchiveFolders`, `ArchiveFind`, `ArchiveEntryViewer` (plain
    classes made by the component); pure `archive-entries` (with spec), `archive-menus`, `archive-extract`,
    `archive-reading`, `archive-view.models`
  - [x] `video-player` (876 -> 397; 2026-12-02; taps pinned first): `PlayerSource`, `PlayerGestures`, `SeekBar` +
    `SeekPreview` (`frameTile`, spec), `seek-streak` (spec), `player-menus`, `player-keys`, `PlayerFullscreen` +
    `LandscapeLock`, `ControlsVisibility`, `PlayerHints`; its spec is at 797 lines
  - [x] `context-menu` (787 -> 224; 2026-12-02): `ContextMenu` in `context-menu.service.ts`, `TouchHold`,
    `page-menus`, `browser-menu` (spec), `context-menu.directive`, `menu-layer`, `menu-target`; `context-menu.ts`
    re-exports, no import changed; `messages.xlf` locations regenerated
  - [x] `api.service` (730 -> 66; 2026-12-02): routes in abstract classes by area chained under `Api`
    (`LibraryRoutes` … `AccessRoutes`, files `api-<area>.ts`); callers, DI and fakes unchanged
  - [x] `viewer` (722 -> 391; 2026-12-02): `PictureZoom` + `clampAxis` (spec), `ProgressivePicture`, `ViewerSteps`,
    `ShownFileMenu`, `ViewerLinks`, `runViewerKey` (spec), `viewer-gestures` (spec), `FormatViewLoader`,
    `useTrickplay`
  - [x] `listing.store` (654 -> 393; rename/remove/save pinned first; 2026-12-02): `ListingItems`,
    `ListingSelection`, `ListingReveal` (`REVEAL_LIMIT` re-exported), `ListingPages`, `browseAgain`; pure
    `listing-tags`, `listing-changes`, `folderAllows`; 8 -> 7 dependencies
  - [x] `formats` (644 -> 272): `text-files`, `archive-files`, `file-extension`, re-exported by `formats.ts`
  - [x] `settings-form.service` (581 -> 398): `SettingsSaving`, `SettingsHistories`, `level-edits`,
    `settings-keys`; 6 -> 2 dependencies
  - [x] `admin-sections` (548 -> 74): `admin-section.models` and 3 section files by sidebar group, re-exported
  - [x] `json-view` (525 -> 399; tree and size keys pinned first): `JsonOutline`, `treeKeyIndex`, `textSizeStep`
    (`reading/text-size-key.ts`: csv, subtitles, text, markdown, epub keep their own copy and could use it)
  - [x] `csv-view` (481 -> 357; 2026-12-02): `CsvGrid` (text, separator, header, filter, sort, cell selected and
    what they make; `isSelected` for the template), `textSizeStep`
  - [x] `text-view` (469 -> 391): `text-menus` (parts, follow, wrap, go to line; spec), `textSizeStep`, forwarders
    as fields
  - [x] `subtitles-view` (451 -> 398): `movedCue` (`subtitles-keys`, spec), `CueFilter`, `parseSubtitleFile`,
    `textSizeStep`
  - [x] `image-editor.dialog` (449 -> 400): `CropFrameDrag` (its banners gone), `cropFields` and `cannotOpenText` in
    `editor-texts`
  - [x] `admin-page` (463 -> 375): `AdminNavigation` (history states, addresses, `go`, `select`, `back`; made in the
    page's injection context), `ChipInViewDirective` + `showChip` in their file (re-exported), `resultsCount` in
    `admin-search`
  - [x] `file-transfers` (496 -> 388): `ArchiveJobToasts` (zip and extraction ends), `TransferUndo` (8 -> 6
    dependencies); `messages.xlf` regenerated (units reordered, same ids and texts)

### Phase 7: rules no tool measures

- [x] `catch (Exception)` reviewed by folder (narrowing = a fix commit with its test): `Files`, `Transfers`, `Sync`
  done (2026-12-02: none narrowed; best-effort catches moved into `Try…` methods); then (2026-12-02) every other
  folder of `Sfe.Core` and `Sfe.Api`: logged catches moved into or renamed as `Try…` methods (Connections, Tasks,
  Logs, Editing, Indexing, Library's `TryTell`, Settings, Thumbnails, Trickplay, Api root, Endpoints, Maintenance,
  Tenancy), job and loop edges kept; `Sfe.Client` (published package) not reviewed: 4 catches, all rethrow or filter
- [x] Catches to narrow or log (each a fix commit with its test, not a refactoring; 2026-12-02): `SettingRows`
  kept broad (options are built synchronously and must not throw) but a failure after a read worked is a warning
  once per outage, an information line when it reads again, Debug before any read worked (first start)
  (`SettingRowsOutageTests`); `TaskHistory.TryInsert`, `TryRecordEndAsync` kept: logged, and they take no token, so
  no cancellation to leave out; `BrowserLauncher`'s two kept: logged, at the start's edge (narrowing `TryOpen` could
  stop the server for a browser); `Program.cs` `SetupStillRequiredAsync`, `NewInstallAsync` kept unlogged with a
  comment: the same read failed and was logged as an error just before
  - [x] `LibraryBrowser.TryTell` and `FolderWatchers.TryTell` (2026-12-02): a listener's exception is logged as a
    warning, the others still told (`FolderChangeListenerTests`, Windows and WSL; `LibraryBrowser` takes a logger)
- [x] Doc comments on public members and exported functions, by folder: `Core/Files` (`Compression` aside),
  `Transfers`, `Sync` done (2026-12-02; `dotnet build src/Sfe.Core/Sfe.Core.csproj --no-incremental
  -p:GenerateDocumentationFile=true` lists the CS1591 left), then the rest (many `<inheritdoc/>`). Then
  `Files/Compression`, `Settings`, `Options`, `Access` (2026-12-02: Sfe.Core CS1591 ~1319 -> 823; settings models and
  `SfeOptions` sections take `<inheritdoc cref>` of their options, `Rights` constants the rights page's
  descriptions, positional records `<param>` on the type). `Data/Entities/Access`, `Tagging`, `Connections`, `Access`'s
  `<param>` tags, `FileTracking`, `Tasks` (2026-12-02: 94, 125, 154, 93, 80, 74 -> 0; the tools
  `doc-warnings.mjs`, `add-doc-comments.py`). The rest of Sfe.Core (2026-12-02/03: 842 -> 0, CS1591 and CS1573;
  overrides and interface members `<inheritdoc/>` by `inherit-doc-spec.py`; `AccessDbContext.Connections.cs` split
  first). Sfe.Api (2026-12-02: 575 -> 0; `ConnectionWriteEndpoints.Transfer.cs` split first; OpenAPI and routes
  identical: neither project writes its documentation file; `Sfe.Client` had none missing). The client's exported
  functions (2026-12-02: 54 -> 0, `ts-exports.mjs`; `settingFieldId`, `isSimpleGroup` moved to `settings-keys.ts`
  to keep `settings-form.service.ts` under 400 lines)
- [x] Section banners gone with their splits: none left in C#; 31 CSS files of one section got a plain header
  comment (2026-12-02); those of `reader.css` (12), `file-management.css` (3) and `admin.css` (2) gone with their
  splits; `account.css`, `files.css`, `folders.css`, `base.css` into folders of parts (2026-12-02, `split-css.mjs`,
  built client identical). TS (2026-12-02): `listing.store`, `search-explain`, `search-query` held one subject
  (banners removed); `search-box`: `tagTermAt`, `historyEntryTarget`; drag and drop in `ItemDrops` (operations
  panel, pinned first) and `QuickLinkDrops`. None left
- [x] Client: member order, `protected`/`readonly` (2026-12-02, `ts-members.mjs`: 233 `readonly`, 9 `protected`,
  56 `private` written by `--fix`, the build and the specs' type check the rest; 132 classes sorted by `--fix-order`,
  a property built from a `computed` going with the computed values; `ListingStore` with `--lazy-this` after reading
  its helpers' constructors; `npm test` 1773 passed). Also done: return types of exported functions (2026-12-02: 7 -> 0,
  `ts-exports.mjs --returns`); no `any` left; `)!` assertions (2026-12-02: 127 -> 27 outside specs): signals read
  again after a check narrowed once (`@let`, `as`, a local), `ConfigService.links` / `libraryLinks` throw as `value`
  does; the 27 left show their reason on their line or in a comment above (a map filled just before, a
  `[data-path]` selector, `.at(-1)` after a length check, constant tables, `getContext('2d')`)
- [x] Async: suffixes and `CancellationToken`: the parameters named `token` renamed `cancellationToken` in `src`
  (107, 2026-12-02); suffixes (2026-12-02): 208 methods returning `Task`/`ValueTask` renamed `…Async`
  (`async-suffix.py`; 204 route handlers: names given by `WithName`, OpenAPI and routes identical), `Detached.Run`
  kept as the `Task.Run` it stands for (a comment says so); test methods keep their names
- [x] Server test files over 800 lines split (2026-12-01): `ApiTests` into 7 classes by subject and `AccessTests`
  into 4 (`SignInRouteTests`, `SessionRouteTests`, `RightsRouteTests`; each with its own fixture, as the route test
  classes are written); `TaggingTests` and `SearchCombinationTests` into 4 partial files each (one fixture whose
  fields the bodies use); names and bodies unchanged, same `--list-tests`
- [x] Test files over 800 lines left (2026-12-01): `ExploreRouteTests` into 4 partial files; `admin-page.spec.ts`
  into 4 specs, `items.spec.ts` into 6, `access.spec.ts` by component into 4; same 1696 tests by name
  (`agents/tools/readability/split-test-class/`)
- [x] `reader.css` split (1710 lines; 2026-12-02): `styles/reader/` holds one file per section, in their order
  (`text`, `editing`, `settings`, `page`, `markdown`, `json`, `csv`, `subtitles`, `pdf`, `epub`, `flash`,
  `highlighting`, `phones`, `archive`), `reader.css` imports them; the built client identical
  (`references.mjs --only client`); banners made header comments
- [x] The other styles over 400 lines (2026-12-02), by section with `split-css.mjs`: `access`, `trickplay` (it also
  held duplicates & moved files, form checks, the tag manager, dialogs on phones, video streams: parts of their own
  in `styles/trickplay/`, to move with phase 9), `admin`, `video-player`, `tasks`, `file-management`, `top-bar`; each
  file imports its folder's parts in order, the built client identical (`references.mjs --only client`); no
  stylesheet over 400 lines
- [x] Repeated CSS values as custom properties (2026-12-02, `css-values.mjs` 53 -> 0): radii, durations, layers,
  colours made from the theme, and the colours over pictures and video in `base/colors.css`; the seek bar's two
  tracks share `--seek-track`, the reader's lines `--reader-rule`; `::backdrop` rules and 4 literals of their own
  keep their value with a comment. Every new `var()` expanded back equals `HEAD`; `npm test` and the e2e quick set
  pass

### Phase 8: checks

- [x] ESLint in `src/Sfe.Web` (warnings), `npm run lint` (2026-12-03: `eslint.config.mjs`, angular-eslint 22; 77
  warnings, all in app code: 5 functions over complexity 25, 4 template conditions over 4, 68 `!`; specs may use `!`)
- [x] ESLint rules made errors (2026-12-03: 68 `!` narrowed (guards, parameters, a type guard for drag events), one
  kept with its reason (`selection-bar`); 5 functions split, 4 template conditions as `computed`; `npm run lint` 0)
- [x] `EnforceCodeStyleInBuild`; CA1502/CA1505/CA1506 as warnings (2026-12-03: the build at 0 warnings: IDE0005 needs
  `GenerateDocumentationFile`, which showed 28 wrong `paramref`/ambiguous `cref` in src, fixed; CS1573 off in tests;
  `SearchPages.After` and `RelinkService.ListAsync` split; CA1506 left a hint in `Endpoints/` and `Program.cs`, whose
  local functions count in `Main`; test nullable warnings fixed; a real bug found by CS9113 fixed apart, `781c80d7`)
- [x] CI workflow on `edge` and pull requests (2026-12-03: `checks.yml`, jobs server and client; the server job run in
  WSL first: all pass; `.html` left out of `format`/`format:check`, 3 `.ts` files formatted)
- [ ] Notes moved into [readability](readability.md), plan deleted, index line and links removed (after phase 9)

### Phase 9: folders and namespaces (after phase 6; before phase 8's last item)

Folders holding too many files are grouped into subfolders by subject, and each moved file's namespace follows its
folder. One folder per item; its grouping is written here before starting.

- [x] Tool: `agents/tools/readability/move-to-folder.mjs` (`git mv`, namespace line, `using`s of the files that use
  the moved types, qualified names, `MovedLogCategories` entries; refuses a partial type split across folders; C#
  only) (2026-12-02)
- [x] `dotnet_style_namespace_match_folder` / IDE0130 made a warning once the moves are done (2026-12-03: 54
  files of folders older than this phase took their folder's namespace (`Files/Jobs`, `Files/Writing`, the tests'
  `Infrastructure/Connections`); not checked in `Sfe.Client` (published API) nor `Data/Entities` (one namespace on
  purpose); OpenAPI, routes, EF identical)
- [x] Log categories of moved classes kept for users' `Logging` keys (`LegacyLogCategories` maps old full names to
  new ones), with its test, before the first move (2026-12-02: the table is `MovedLogCategories.All`; a rule naming
  an old full name, also as `Sfe…`, is copied to the new one unless a rule names that already;
  `EveryMovedClassExistsUnderItsNewName` checks the table)
- [x] `src/Sfe.Api/Endpoints` (196 files): `Installing` (`Setup*`, `Installation*`, `Migration*`, `GettingStarted*`),
  `Sessions` (`Session*`, `SessionList*`, `SignInServices`, `SecondStep*`, `PasswordReset*`, `SignOutEverywhere*`,
  `AccountSessionServices`), `UserAccounts` (`Access*`, `Account*` but sessions, `SecondStepResetServices`, `Token*`,
  `AccessTokensConfig`, `RevokedTokens`), `MyAccount` (`OwnEmail*`, `QuickLink*`, `HomeFolder*`, `RecentFile*`,
  `ShareLink*`), `FolderRights` (`FolderRule*`, `ManagedSpace`, `FolderAccessReports`, `ItemAccessReport`),
  `Administration` (`Tenant*`, `System*`, `Log*`, `Mail*`, `KeepAlive*`, `Task*`), `AppSettings` (`Config*`,
  `Settings*`), `Browsing` (`Browse*`, `Library*`, `ListingAccess`, `FileLink*`, `SharedFileServices`, `Storage*`,
  `Property*`), `ChangeFeed` (`Change*`, `ConnectionFeed`), `FileManagement` (`File*` but tracking and links,
  `TrashServices`, `RefusedAttempt`, `Version*`, `FoundVersion`, `Upload*`), `Viewers` (`Text*`, `Editor*`, `Epub*`,
  `Flash*`, `Trickplay*`, `Streaming*`), `ArchiveFiles` (`Archive*`, `Explore*`, `ExploredArchive`; not `Archives`: a
  class of `Files`), `Scanning` (`Scan*`, `FileTracking*`, `SearchProblems`), `FileTagging` (`Tag*`,
  `FolderDefaultTagEndpoints`), `SyncJobs` (`Sync*`, `ScheduledSyncRuns`), `ConnectionSetup` (`Connection*` of
  providers, sign-in, list, managers, folder rules, index; `ProviderSecretServices`), `ConnectionWrites`
  (`ConnectionWrite*`, `ConnectionUpload*`, `ConnectionMoves`, `Transfer*`), `ConnectionFiles` (the other
  `Connection*`, `OpenConnection`, `PreviewRequest`, `RemoteFileResult`, `RemoteRanges`); `ApiEndpoints`,
  `ProblemLog`, `Help*` stay. Not `Configuration` (`Microsoft.Extensions.Configuration`), nor `Tags`
  (`Sfe.Client.Tags`)
  (2026-12-03: 192 files moved; `ApiEndpoints` calls the `Map…Endpoints` extensions without naming a type: the tool
  now adds a using for a moved type's extension method called; OpenAPI, routes, EF identical)
- [x] `src/Sfe.Core/Files` (79): `Jobs` (exists; `FileJob*`, `IFileJobAccess`, `CompressOptions`, `ConflictChoice`,
  `ClashSide`), `TrashBin` (`Trash*`, `LinksInsideException`, `PreviousVersions`, `DeletedPreviews`), `ChunkedUploads`
  (`Upload*`, `IUploadAccess`, `ChunkDigest`), `ZipArchives` (`Archives` and partials, `Archive*`, `IArchiveAccess`,
  `EpubEntries`), `MovedPaths` (`PathMove*`, `AccountPathMoves`, `LibraryPathMoves`, `IndexRowMoves`,
  `PreviewCacheMoves`), `PropertyReads` (`Properties`, `PropertyJob*`, `IPropertyAccess`, `ItemDetails`,
  `FolderTotals`, `ChecksumAlgorithm`), `DiskAccess` (`Disk*`, `MountPoints`, `FileTree`, `UnreadableException`,
  `StorageUsage`), `TextFiles` (`FileContent` and partial, `FileRead`, `FileVersion`, `*Text`, `TextCodec`,
  `TextPart*`, `Overwrite*`, `Subtitles`), `FileChanges` (`FileOperation*`, `FileDeletes`, `FileRenames`, `FileNames`,
  `NewNameChecks`, `ExistingItem`); `FileActor`, `WorkFolder` stay. Not named like their classes (`Trash`,
  `Uploads`, `Archives`, `Properties`, `PathMoves`)
  (2026-12-03: 77 files moved, 10 log categories recorded; OpenAPI, routes, EF identical; full suite 3034 passed, 1
  known race (`OwnEmailRouteTests` read a mail still being written; passed 3 times alone, fixed after))
- [x] `src/Sfe.Core/Access` (78): `RightSets` (`Rights`, `Right*` but the evaluator, the `*Rights` parts of the
  catalog), `FolderPolicies` (`Folder*`, `KeptFolderRule`, `GroupRules`, `PathFilter*`, `PathRegion`,
  `EffectiveAccess`, `RightsEvaluator`), `Passwords` (`Password*`, `NewPasswords`, `Reset*`, `MailResets`,
  `AccountRecovery`, the `CommonPasswords/` list), `TwoStep` (`SecondStep*` but resets, `ISecondStepProtector`,
  `Totp`, `Base32`), `SigningIn` (`SignIn*`, `*UserDirectory`, `Directory*`, `SessionInfoRow`, `SessionStore`),
  `TokensAndLinks` (`AccessToken*` but rights, `ShareLink*`), `EmailAddresses` (`AccountEmail*`, `EmailBegin`,
  `EmailConfirmations`, `PendingEmail`), `PersonalPlaces` (`HomeFolder*`, `QuickLink*`, `RecentFile*`), `ServerSetup`
  (`Setup*`, `GeneratedSetupCode`, `GettingStarted*`, `SecretFiles`); the `AccessService` partials, `AccessChanges`,
  `AccessModels`, `AccessSubject`, `GroupChanges`, `GroupHomeFolder`, `NewTenants`, `TenantBinding` stay
  (2026-12-03: 87 files and the password list moved (`Sfe.Core.csproj` names its new path); 9 log categories;
  OpenAPI, routes, EF identical; 8 crefs rewrapped; full suite 3035 passed)
- [x] `src/Sfe.Api/Security` (71): `RightChecks` (`Right*` of the routes, `Folder*`, `PathVerdict`, `SessionOnly*`),
  `BearerAccess` (`AccessToken*`, `BearerTokens`, `JobToken`), `SessionCookies` (`SfeSession`, `InstanceCookie*`,
  `KnownDevices`, `SessionRows`, `BrowserNames`), `SignInSteps` (`SignIn*`, `SecondStep*` but secrets, `Password*`,
  `Recovery*`, `ProviderSignInLimit`, `FastSignIn`), `ExposureChecks` (`Exposure*`, `ProxySighting`,
  `UnannouncedProxy`, `SecurityHeaders`, `AppPolicySource`), `PlayerLinks` (`FileLink*`, `FlashLink*`, `ArchiveLinks`,
  `PendingArchive`), `JobChecks` (`ArchiveAccess`, `ConnectionJob*`, `FileJobAccess`), `RateLimits` (`AddressKeys`,
  `RequestLimits`, `CatalogBuildLimits`, `ArchiveUnlocks`), `InstallChecks` (`Installation*`, `Local*`, `ServerMode*`),
  `ServedFiles` (`LibraryContent`, `LibraryLinks`, `ServerFiles`), `ProtectedSecrets` (`ConnectionCredentials`,
  `MailPasswordProtection`, `SecondStepSecrets`); `AccessState`, `CurrentAccess`, `RequestGuard`,
  `SecurityServiceCollectionExtensions` stay
  (2026-12-03: 71 files moved, 5 log categories; `ScanEndpoints` split first (a `using` took it to 401 lines);
  the tool now finds extension methods (`.RequireRight(`); OpenAPI, routes, EF identical; full suite 3035 passed)
- [x] `src/Sfe.Core/Connections` (64), `Connections/Indexing` (53)
  - [x] `Connections`: `Rules` (`ConnectionRule*`, `ConnectionMoveComparison`), `Sharing` (`ConnectionAccess`,
    `ConnectionSharing`, `ConnectionPolicies`, `ConnectionPolicyModels`, `ConnectionLevel`, `ConnectionLevels`,
    `ConnectionFolders`, `ConnectionFirstUses`), `SignIns` (`ConnectionSignInFlow`, `PendingSignIns`, `SignInModels`,
    `SignInReturn`, `ProviderApp`, `ProviderAppField`, `ProviderApps`, `ProviderSecrets`), `Outbound` (`Outbound*`,
    `PublicAddresses`), `Uploading` (`RemoteUpload*`, `SpooledUploads`; not `Uploads`: a class of `Files`),
    `Listings` (`RemoteListings`, `RemoteListingModels`, `RemoteSnapshot`, `RemoteSnapshotKey`, `RemoteSort`,
    `RemoteReadOnlyFolders`), `ItemChanges` (`ConnectionChanges`, `ConnectionItemChange`, `ConnectionItemChangeKind`);
    the storage contracts (`IRemoteStorage`, `IConnectionProvider`, `Remote*` models, errors, paths),
    `ConnectionService`, `ConnectionProviders`, `ConnectionGates`, `ConnectionRows`, `RemoteArchives` stay
    (2026-12-02: 43 files moved, 21 left; OpenAPI, routes, EF identical; full suite ran once with `Indexing`)
  - [x] `Connections/Indexing`: `IndexListings` (`IndexListing*`, `RemoteIndexListings`), `IndexSearch`
    (`RemoteIndexSearch`, `RemoteSearch*`), `IndexTags` (`RemoteFileTagRows`, `RemoteFileTags`, `RemoteScopeTagger`,
    `RemoteTag*`, `RemoteTaggedFile`), `Following` (`ConnectionWatch`, `ConnectionWatchers`, `ConnectionFollow`,
    `ConnectionFollowResult`, `RemoteChangePage`, `RemoteChangeReader`), `Syncing` (`ConnectionIndexJob`,
    `ConnectionIndexRun`, `ConnectionIndexProgress`, `ConnectionIndexResult`, `ConnectionIndexStatus`,
    `ConnectionIndexTarget`, `RemoteListingPass`, `GatedIndexSource`, `IRemoteIndexSource`, `RemoteIndexReport`);
    `ConnectionIndexes`, `ConnectionIndexer`, `ConnectionIndexSources`, `ConnectionIndexUpdates`,
    `ConnectionIndexLocks`, the rows' writers, keys, trees and cleanup stay
    (2026-12-02: 39 files moved; OpenAPI, routes, EF identical; full suite 3034 passed, 1 known SQLite race
    (`RemoteIndexSearchTests`, passed 3 times alone))
- [x] `src/Sfe.Core/Options` (48)
  (`Viewing`: `PlayerOptions`, `StreamingOptions`, `StreamingMode`, `ThumbnailOptions`, `TrickplayOptions`,
  `ReadingOptions`, `ReadingProfileOptions`, `DataServerUrl`; `FileHandling`: `FileManagementOptions`,
  `FileTrackingOptions`, `DuplicateOptions`, `SimilarVideoOptions`, `RelinkOptions`, `TrashOptions`, `UploadOptions`,
  `EditorOptions`, `ArchiveOptions`, `FileTypeOptions`, `LinksOutsideLibrary`, `WorkFolderLocation`; `Accounts`:
  `SecurityOptions`, `SecondStepRequirement`, `AccessTokenOptions`, `RightOptions`, `TenantOptions`, `SetupOptions`,
  `BackupOptions`; `Email`: `MailOptions`, `MailResetFor`, `MailSecurity`, `MailTransport`; `Browsing`:
  `BrowseOptions`, `SearchOptions`, `ScanOptions`, `TagOptions`, `AppearanceOptions`, `Theme`, `StartPage`;
  `Server`: `KeepAliveOptions`, `KeepAliveMethod`, `KeepAliveMode`, `TaskOptions`, `LogOptions`, `DatabaseOptions`,
  `DatabaseProvider`, `ConnectionOptions`, `ConnectionCacheOptions`; `SfeOptions` stays)
  (2026-12-02: 47 files moved; `Program.cs` has no namespace: the tool now reads its usings; 5 comments rewrapped;
  OpenAPI, routes, EF identical; full .NET suite 3035 passed, with the `Transfers` subfolders' rename)
- [x] `src/Sfe.Core/Files/Compression` (35), `Transfers` (33), `Sync` (33), `Settings` (26)
  - [x] `Settings` (31): `Levels` (`SettingLayers`, `SettingRows`, `SettingSources`, `SettingLevel`, `SettingScope`,
    `StoredSetting`, `ResolvedSetting`, `SettingState`, `LevelChange`, `SettingChanges`), `Validation`
    (`SettingsValidation`, `ViewingChecks`, `SettingErrors`), `Models` (`EditableSettings` and its section models);
    the `SettingsService` partials, `SettingsStore`, `SettingCatalog`, `SettingDefinition`, `SettingKeys` stay
    (2026-12-02: 22 files moved, 80 rewritten; OpenAPI, routes and EF identical; `MovedLogCategories` holds
    `SettingLayers`, `SettingRows`: the tool records only classes something logs as)
  - [x] `Files/Compression` (52 with partials): `Catalogs` (`ArchiveCatalog` and partials, `ArchiveCatalogs`,
    `ArchiveCatalogState`/`Status`/`Summary`, `ArchivePage`, `ArchiveCursor`, `ArchiveSearchCursor`,
    `ArchiveSearchPage`, `ArchiveTrail`, `ArchiveFolder`, `ArchiveFile`, `CatalogSource`, `PageBounds`,
    `ArchiveBuildGate`), `Reading` (`ArchiveReader` and partials, `ArchivePass`, `EntryLimits`, `SevenZipList`,
    `ZipDirectory` and partials, `ZipEncryption`, `ZipCipher`), `Streams` (`Crc32`, `CrcCheckStream`,
    `DeclaredSizeStream`, `SliceStream`, `WindowStream`, `ReadOnlyStream`), `Extraction` (`ArchiveExtractor`,
    `ExtractLeftOut`, `ExtractLimits`, `ExtractRequest`, `ExtractResult`), `Writing` (`ZipWriter` and partials,
    `ZipEntrySource`); `ArchiveEntry`, `ArchiveEntryKind`, `ArchiveEntryNames`, `ArchiveException`, `ArchiveFormat`,
    `ArchiveFormats` stay (2026-12-02: 45 files moved; OpenAPI, routes, EF identical; `ArchiveCatalogs` logged. Tool
    fixed: the log table is read before `git mv`, a qualified name CSharpier broke before a dot is found)
  - [x] `Transfers` (33): `Library` (`LibraryDisk`, `LibraryTransferEndpoint`, `LibraryTransferErrors`,
    `LibraryTransferTags`, `LibraryTransferWrite`, `LibraryTransfers`), `Remote` (`RemoteTransferChecks`,
    `RemoteTransferEndpoint`, `RemoteTransferSide`, `RemoteTransferWrite`), `Hashes` (`ContentHashes`,
    `IncrementalContentHash`, `TransferHashes`), `Jobs` (`TransferJobs`, `TransferRun`, `TransferStart`,
    `TransferRetries`, `TransferRetry`, `TransferSummary`, `TransferStatuses`, `TransferTally`, `TransferSignIns`,
    `TransferSamePlace`, `TransferModels`); the interfaces, `TransferStream`, `TransferFileWriter`,
    `TransferFilePlacer`, `TransferCalls`, `TransferSides`, `TransferTagSides` stay
    (2026-12-02: 24 files moved; OpenAPI, routes, EF identical; the full suite ran once over this and `Sync`)
  - [x] `Transfers/Library` and `Remote` renamed `LibrarySide` and `RemoteSide`: a subfolder named like a top-level
    namespace (`Library`, `Files`, `Mail`…) makes a qualified `Library.X` inside `Transfers` bind to it
    (2026-12-02: `git mv` of the two folders, `Transfers.Library`/`Remote` rewritten in 24 files; checks as a move)
  - [x] `Sync` (33): `Runs` (`SyncRun`, `SyncRunner`, `SyncRunning`, `SyncStart`, `SyncProgress`, `SyncEnd`,
    `SyncDryRunEnd`, `SyncRunView`, `SyncStoppedException`, `SyncSummary`, `SyncTally`, `SyncCounts`,
    `IScheduledSyncRuns`), `Deletes` (`SyncDeletePass`, `SyncDeleteScan`, `SyncDeletion`, `SyncGuards`), `RunFiles`
    (`SyncFiles`, `SyncLines`, `SyncLineWriter`, `SyncListItem`, `SyncRecords`), `Jobs` (`SyncJobStore`,
    `SyncJobInput`, `SyncJobChecks`, `SyncExclusions`, `SyncMode`, `SyncPlace`); `SyncAction`, `SyncDecision`,
    `SyncFolder`, `SyncProblem`, `SyncProblemKind` stay
    (2026-12-02: 28 files moved; OpenAPI, routes, EF identical; full .NET suite 3035 passed with `Transfers`)
- [x] `tests/Sfe.Tests` (249 files at its root): by area, mirroring `src/`: `Accounts` (`Access`, `AccountEmail`,
  `EmailConfirmations`, `OwnEmailRoute`, `UpdateUser`, `Tenant`, `HomeFolder`, `QuickLink`, `RecentFile`),
  `SigningIn` (`AccountResetRoute`, `KnownDevice`, `Password*`, `RecoveryNotices`, `ResetCodes`, `SecondStep*`,
  `Session*`, `SignIn*`, `SignOutEverywhere`, `Totp`), `TokensAndLinks` (`AccessToken*`, `ShareLink`), `AccessRights`
  (`AnonymousRoute`, `FolderAccessRoute`, `FolderPolicy`, `FolderRule*`, `ItemAccessRoute`, `RightCatalog` with its
  folder, `RightsRoute`), `Installing` (`GettingStartedRoute`, `Installation`, `LocalStart`, `ServerMode`,
  `SetupName`, `SecretFiles`, `ProgramFolderAccess`), `WebSecurity` (`AppPolicy`, `ExposureCheck`,
  `IsolationHeaders`, `UnannouncedProxy`, `VersionDisclosure`, `RequestGuard`, `ForwardLimit`), `PublicApi`
  (`Api`, `ApiBreaks`, `OpenApi*`, `RouteExport`, `ProblemTypes`, `VersionRoute`, `ClientConfigRoute`, `Help*`),
  `AppSettings` (`ConfigRoute`, `ConfigurationWatcher`, `DashboardLayout`, `EditableSettingsRoundTrip`,
  `LayeredSettings`, `ServerLevelCache`, `Setting*`, `Settings*` with the `SettingsValidation/` answers,
  `StartPage`), `Mailing` (`Mail*`, `SmtpMailSender`), `Upgrading` (`CacheLayoutUpgrade`, `LegacyLogCategories`,
  `LegacyPath`, `*Migration`, `WorkFolderUpgrade`), `Administration` (`KeepAlive*`, `Log`, `Task*`), `TestTools`
  (`TestSamples`, `TestServerMemory`, `SlowWork`, `FakeStorage`), `ArchiveFiles` (`Archive*`, `CompressJob`,
  `EpubEntries`, `ExploreRoute`, `Extract*`, `SevenZipList`, `Zip*`), `FileManagement` (`ChunkDigest`, `DiskWrites`,
  `FileJob*`, `FileNames`, `FileOperations`, `FileRoute`, `FolderMerge`, `ItemsBeingWritten`, `PreviousVersions`,
  `Trash*`, `Upload*`), `Browsing` (`BrowseRoute`, `ChangeFeedRoute`, `DiskSpace`, `Library*` but transfers,
  `MountPoints`, `Propert*`, `RawFileRoute`, `ServerFiles`, `StorageRoute`), `Viewers` (`Editor`, `FileContent`,
  `Text*`, `Subtitles`, `FlashRoute`, `Streaming`, `Trickplay`, `FfmpegInput`, `Media*`, `ImageAnimation`),
  `Scanning` (`AttachIndexData`, `FileFingerprint`, `FileTracking`, `FolderChangeListener`, `FolderExclusion*`,
  `FolderWatchers`, `IndexAndSearch`, `IndexRoute`, `Listing*`, `ScanDescription`), `Searching` (`Search*`),
  `FileTagging` (`FileTagChange`, `FolderDefaultTag*`, `Tag*`, `Tagging`), `Duplicates` (`DuplicateRemover`,
  `SimilarVideo*`, `VideoMatcher`), `ConnectionSetup` (`Connection*` of access, credentials, data, gates, limits,
  policies, providers, routes, service, settings, sign-in, wizard; `OutboundPolicy`), `ConnectionRules`
  (`ConnectionFolder*`, `ConnectionRule*`), `ConnectionFiles` (`Connection*` of content, files, previews, read-only,
  relay, tags, uploads, writes; `RemoteFileTags`, `RemoteListing*`, `RemotePaths`, `RemoteUploads`,
  `SpooledUploads`), `RemoteIndexing` (`ConnectionIndex*`, `ConnectionSearchRoute`, `RemoteIndex*`), `CloudDrives`
  (`Dropbox*`, `GoogleDrive*`, `Nextcloud*`), `FileProtocols` (`Ftp*`, `Sftp*`, `WebDav*`, `FileServer*`),
  `Transferring` (`ContentHash`, `*TransferEndpoint`, `Transfer*`), `SyncJobs` (`Sync*`); `MSTestSettings` stays.
  Not named like a namespace of `src/` nor a class (`Mail`, `Settings`, `Sync`, `Transfers`, `ConnectionIndexes`)
  (2026-12-03: 248 files and the two answer folders moved into 28 subfolders; `Rights`, `AccessTokens` and
  `ApiContract` renamed after the first build: classes of `src/` and of `Infrastructure` (a test folder shadows a
  class even when the code reaches it through a `using`); `ApiTests` reaches `src/` with one more `..`)
- [x] Client: `app/files` (69), `app/core` (44), `app/account` (26); a component's `.ts`, `.html`, `.css` and spec
  count as one item. Tool first: `move-ts-to-folder.mjs` (relative imports, dynamic `import()`s, `vi.mock`s and
  `templateUrl`/`styleUrl` of the moved files and of the files importing them)
  - [x] `app/files` (62 items): `commands` (`*-commands`, `file-actions`, `file-clipboard`, `drag-items`,
    `item-command-texts`, `item-drops`, `item-menu`, `item-scope`), `uploads` (`chunk-digest`, `picked-files`,
    `place-uploads` spec, `upload*`, `uploads*`), `transfers` (`file-transfers`, `place-transfers`, `transfer*` but
    commands, `operations-*`), `archives` (`archive-job-toasts`, `compress*`, `extract*`, `downloads`), `properties`
    (`access-texts`, `item-access`, `place-properties`, `properties*`, `version*`), `deleting` (`delete*`,
    `trash-*`), `undo` (`undo` spec, `undo-made`, `undo-texts`); `file.models`, `file-dialog-texts`,
    `folder-browser`, `name.dialog`, `batch-rename.dialog`, `partial-files`, `writing-progress` and the specs
    `files`, `place-files`, `comfort` stay
    (2026-12-03: 75 files moved; same translation units once the templates were left out of Prettier (it rewrapped
    an `i18n` text: new id); build the same but minified names (modules in another order); `npm test` 1773 passed)
  - [x] `app/core` (45 items): `api` (`api-*`, `api.service`), `models` (`*.models`), `browser` (`canvas-probe`,
    `scrollbar-width`, `visible-interval`, `preferences`, `theme.service`), `feedback` (`toast.service`,
    `notifications`, `undo-history`); the rest stays
    (2026-12-03: 34 files moved; build identical but `3rdpartylicenses.txt`'s order; same translation units;
    `npm test` 1773 passed)
  - `app/account`: 18 items, under the threshold: stays
- [x] Notes: `source-layout`, the `Code` columns of the areas' indexes (`agents/docs/*/README.md`) and the feature
  notes name the new folders (2026-12-03: `source-layout` names every new subfolder; 5 paths written `Sfe.Api/…` or
  `Sfe.Core/…` fixed by hand, a form `rename-in-notes.py` now knows; the indexes' folders all exist)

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
   Trap (2026-12-03): `npm run format:check` fails on 106 templates (`.html`) at `edge`: Prettier would rewrap
   them, and in an `i18n` element that changes the text's whitespace, so its translation id. Before CI runs it:
   format the templates once and check `extract.mjs` (same ids), or leave `.html` out of `format:check`.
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
  before the move, as phase 6's splits are. A subfolder is never named like a namespace under `Sfe.Core` or `Sfe.Api`
  (`Library`, `Files`, `Mail`, `Streaming`, `Tasks`…): inside the folder, a qualified `Library.X` would bind to it.
  Nor like a class (`Rights`, `AccessTokens`, a test helper's `ApiContract`): the namespace hides the class even
  where a `using` brings it, and the build fails (`CS0118`, `CS0234`).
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

Phases 5 and 6 interleave per class: name the steps (5), then split by what the steps share (6). Phase 7 goes with
whichever phase touches the file. Phase 8.1 (ESLint, with the rules as warnings) can start now: phase 4 is done for
the client. Phase 9 follows phase 6 folder by folder, when no other work is open in the folder; the plan is deleted
after it.

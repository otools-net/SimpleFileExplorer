# Source layout

```
src/Sfe.Core/           Domain library, no ASP.NET dependency; DI in ServiceCollectionExtensions (singletons):
                        AddSfeCore = one library's services, AddSfeAccess = the server's accounts and settings levels
  Access/               AccessService (libraries, accounts, groups), AccessChanges; by subject: RightSets/
                        (RightCatalog, Rights ids), FolderPolicies/ (RightsEvaluator, folder rules), SigningIn/
                        (SignInService, IUserDirectory), Passwords/ (PasswordHashing, resets), TwoStep/, TokensAndLinks/
                        (access tokens, share links), EmailAddresses/, PersonalPlaces/ (home folder, quick links, recent
                        files), ServerSetup/ (SetupService, GeneratedSetupCode: the code made when none is configured)
  Data/                 SfeDbContext, Migrations (SQL Server), DatabaseInitializer, SfeDatabase; AccessDbContext,
                        AccessMigrations (its own history table), AccessDatabaseInitializer
    Entities/           one class per file in Index/ Tags/ MissingFiles/ Tasks/ Access/, all in namespace Otools.Net.Sfe.Core.Data
  Indexing/             DirectoryIndexer, ScanCoordinator (background scan), FileFingerprint (partial SHA1),
                        MediaDimensions (image headers / ffmpeg → Width, Height)
  Library/ Paths/       LibraryBrowser, MediaClassifier, NaturalComparer / LibraryPaths (root-relative, escape-proof)
  Search/               SearchQuery (parser), SearchPredicateBuilder, FileSearchService
  Tagging/              TagService, TagGraph (parent inheritance), built-in tags, colors
  Thumbnails/           ThumbnailService (disk cache, concurrency gate), Ffmpeg (locate + run)
  Trickplay/            TrickplayService (background passes + player queue), VideoFingerprint
  Streaming/            VideoStreamer (probe + ffmpeg → fragmented MP4 while it plays), VideoStreams (server-wide list + limit)
  FileTracking/         DuplicateFinder/Remover, RelinkService, MissingFileRecorder, SimilarVideoFinder, VideoMatcher
  Editing/              EditedImages (saves the web editor's pictures as new files: format check, name, index)
  Upgrades/             InstalledVersion (the install's version, ServerProperties table), Changelog (CHANGELOG.md parser),
                        SemanticVersion
    Steps/              IUpgradeStep + UpgradeSteps.All (changes outside the DB schemas), one folder per version:
                        V1_40_0/ShardCacheLayout (caches → ab/cd/rest)
  Files/                FileActor, WorkFolder; by subject: Jobs/, TrashBin/, ChunkedUploads/, ZipArchives/,
                        Compression/ (Catalogs/ Reading/ Streams/ Extraction/ Writing/), MovedPaths/, PropertyReads/,
                        DiskAccess/ (DiskWrites, FileReplacing…), TextFiles/, FileChanges/, Writing/
  Connections/          ConnectionService, IRemoteStorage + IConnectionProvider; one folder per provider (Dropbox/ Ftp/
                        GoogleDrive/ Nextcloud/ Sftp/ WebDav/ FileServers/); Rules/, Sharing/, SignIns/, Outbound/,
                        Uploading/, Listings/, ItemChanges/, Previews/; Indexing/ (IndexListings/ IndexSearch/
                        IndexTags/ Following/ Syncing/)
  Transfers/ Sync/      Transfers: LibrarySide/ RemoteSide/ Hashes/ Jobs/; Sync: Runs/ Deletes/ RunFiles/ Jobs/
  Logs/                 AuditLogProvider (every logger's entries, queued) + AuditLogService (database, daily files,
                        search, purge)
  Backup/               BackupWriter (zip of databases + config files, manifest, README)
  Tasks/                BackgroundTasks (status/start/cancel of every job), TaskScheduleService (+ loop),
                        ScheduleCalculator, TaskHistory (TaskRuns), TaskRunLog + TaskLogProvider (run logs)
  Settings/ Options/    SettingsStore (server level, settings.json)/Service, SettingCatalog (scope and right of each
                        key); Levels/ SettingLayers (resolution by level), SettingRows (library/user rows); Models/
                        EditableSettings and its sections; Validation/ SettingsValidation /
                        SfeOptions ("Sfe" section), its sections by subject: Viewing/, FileHandling/, Accounts/,
                        Email/, Browsing/, Server/
src/Sfe.Api/            Program.cs, Endpoints/ (below), TrickplayWorker, TaskScheduleWorker, AuditLogWorker, PortableBuild,
                        AppVersion, StartupErrors (bad JSON, port in use), BrowserLauncher (portable: open the browser),
                        WindowsServiceSetup (--install-service); wwwroot/ = the built client (generated, git-ignored)
  Endpoints/            ApiEndpoints (maps them all), one folder per subject: Installing/ Sessions/ UserAccounts/
                        MyAccount/ FolderRights/ Administration/ AppSettings/ Browsing/ ChangeFeed/ FileManagement/
                        Viewers/ ArchiveFiles/ Scanning/ FileTagging/ SyncJobs/ ConnectionSetup/ ConnectionWrites/
                        ConnectionFiles/
  Security/             CurrentAccess (the request's account, library, rights), RequestGuard (setup gate, X-SFE-Request,
                        /api/docs); RightChecks/ (RequireRight + policy provider), SessionCookies/ (SfeSession),
                        SignInSteps/, BearerAccess/ (access tokens), PlayerLinks/ (FileLinks: player tokens),
                        InstallChecks/ (InstallationAccess: setup code -> token of the installation page),
                        ExposureChecks/, RateLimits/, JobChecks/, ServedFiles/, ProtectedSecrets/
  Tenancy/              TenantRegistry/TenantHost (one AddSfeCore container per library), TenantMiddleware +
                        TenantRequestServices (routes get their library's Core services)
  Maintenance/          MigrationCoordinator (version check at start-up, the update gate, the update itself),
                        BackupSources (what a backup holds) + BackupDownloads (one-time links of the update page),
                        InstallationSettings (data/installation.json: root, Urls, ffmpeg from the web)
src/Sfe.Web/            the web client (Angular workspace: angular.json, package.json, proxy.conf.json)
  public/               copied as is: favicon.svg
  src/theme-boot.ts     classic script run before first paint (theme), compiled alone by `npm run boot`
  src/testing/          setup.ts (jsdom stand-ins, angular.json test > setupFiles), fakes.ts (mockApi, builders, settle)
  src/styles.css        imports styles/*.css, one partial per area of the page
  src/app/core/         ConfigService (+ Urls, rights: can/canAny), rights (right ids, SETTINGS_RIGHTS), format, paths,
                        CopyPathService; api/ (Api, the only HTTP client: one file per group of routes), models/ (API
                        shapes), browser/ (preferences in localStorage, ThemeService, scrollbar width…), feedback/
                        (ToastService, notifications, undo history)
  src/app/files/        file management: commands/ (the item menu and its commands), uploads/, transfers/ (moves and
                        copies, operations panel), archives/, properties/ (sheet, access, versions), deleting/ (delete
                        dialog, trash), undo/
  src/app/account/      LoginPage (`login`), SetupPage (`setup`: code, library, administrator), SetupCodeSteps (how to set
                        the code), InstallationForm (folder, network, ffmpeg; also System › Installation), AccountSection
  src/app/migration/    MigrationPage (`migration`: the update after an upgrade), changelog.ts (inline Markdown of items)
  src/app/access/       People (Accounts, Groups, GuestAccess) and Libraries sections of the admin page
  src/app/shared/       icon + IconSprite, SheetComponent (dialog card), BusyDirective, highlight, toasts, empty state,
                        FolderPicker (click through the server's folders)
  src/app/library/      the listing page: LibraryPageComponent, ListingStore (state), library-route, Dialogs registry,
                        topbar/ location/ items/ search-explain/ scan/ sidebar/ quick-links/ viewer/, selection bar
  src/app/player/       VideoPlayerComponent, PlayerPageComponent (`player?path=&t=`)
  src/app/admin/        AdminPageComponent (`admin?section=&page=`), admin-sections.ts (sidebar groups, sections, sub-pages), System section
  src/app/settings/     settings-schema.ts (types, TABS) and tabs/ (one file per section), SettingsForm (one form for every settings tab), SettingsPanel (one tab)
  src/app/editor/       ImageEditorDialog (over the viewer), edits.ts (operations, EDIT_KINDS, renderEdits), crop.ts
  src/app/tags/ trickplay/ tracking/   their dialogs, sections of the admin page and parts
  src/app/logs/         LogsSection (Administration › Logs › Log), logs.ts (filters → api/logs query)
  src/app/tasks/        TasksSection (sub-pages Tasks/Schedules/History of the admin page), ScheduleForm, TaskHistory, tasks.ts wording
tests/Sfe.Tests/        unit, SQLite integration, HTTP tests, one folder per area (Accounts/ SigningIn/ FileManagement/
                        ConnectionFiles/ CloudDrives/…); Infrastructure/ = TestLibrary + CoreServices + ApiClients
build/                  build.ps1 / build.sh (portable packages), portable/appsettings.json, windows/ linux/ smoke tests,
                        windows/*.cmd (install-service / uninstall-service, published in the win-x64 package)
agents/docs/            these notes for agents, one small file per topic, indexed by each area's README.md
agents/tools/           reusable helpers for agents, one folder per job, each with a README.md
  docs-screenshots/     regenerates docs/images (run.mjs = everything; cdp.mjs = headless Edge driver) + check-links.mjs
CHANGELOG.md            what each version of the newest major added or fixed, and Unreleased
changelog/              the earlier majors, one file each (1.x.md: 1.33.0 on; earlier versions are not recorded)
docs/                   end-user documentation: installation, first-start, configuration, upgrading, user-guide/,
                        administration/ (one page per admin section), reference/, images/ (screenshots)
Directory.Build.props   the app version (all projects)
```

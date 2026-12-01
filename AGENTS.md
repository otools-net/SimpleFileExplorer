# AGENTS.md

Guidance for AI agents working on this repository. This file is an **index**: the basic rules, then where each
functionality lives (its notes in `agents/docs/` and its code). `README.md` is the short overview for users, `docs/` the
end-user documentation; building, testing and the code are described in `agents/docs/`.

**SFE — Simple File Explorer**: self-hosted web file explorer for a home media library (browse, preview
photo/video/audio, index, search, tag, find duplicates and similar videos), with accounts, rights and several libraries.
.NET 10 minimal APIs + EF Core (SQL Server, SQLite and PostgreSQL) in `src/Sfe.Core` / `src/Sfe.Api`, Angular client in
`src/Sfe.Web`, tests in `tests/Sfe.Tests`. **It is in production**: every change keeps existing installs working.

## Keeping these notes current

- Add what the next agent would need (a convention, a gotcha, a command that works or fails), fix or delete what is
  wrong. One fact per bullet, short.
- Details go in `agents/docs/<area>/<topic>.md`, **one small file per functionality**: prefer a new file over growing
  one that already covers several things. Each file starts with its title and the code files it is about.
- This file stays an index: a new topic file gets one line in the table below (what it covers, where the code is);
  never put implementation details here.
- Areas: `architecture/` (how the app is put together), `development/` (rules for changing it), `environment/`
  (commands, build, this machine), `features/` (one file per function of the app).
- Link between notes with relative links; `node agents/tools/docs-screenshots/check-links.mjs` checks them.
- A plan (`agents/docs/development/*-plan.md`) is removed once its epic is finalized: move what stays true (decisions,
  gotchas, how it works) into the feature notes, then delete the plan, its line in the index and every link to it
  (`check-links.mjs` finds them). Git history keeps it; work still left becomes a new, smaller plan or a bullet.

## Basic rules (details in the linked notes)

- **Production:** a change to the database, stored files, caches or settings ships with its tested migration path
  ([production-upgrades](agents/docs/development/production-upgrades.md)); both DB providers must work
  ([database](agents/docs/development/database.md)).
- **Version + changelog:** each commit on `edge` adds its lines under `## Unreleased` in `CHANGELOG.md`; the version
  is bumped only when `edge` is merged into `main` (patch for fixes only, minor for a feature); none for
  docs/tests/build only ([versioning-and-changelog](agents/docs/development/versioning-and-changelog.md)).
- **Tests** come with every feature and fix; not done until `dotnet test` and `npm test` pass
  ([testing](agents/docs/development/testing.md)); run them with `node agents/tools/tests/run.mjs [dotnet|web|e2e]`,
  which names the failed tests on the first run (never `dotnet test | tail`) ([tests tool](agents/tools/tests/README.md));
  a new or changed .NET test also runs on Linux in WSL, and the whole .NET suite does before a version bump or tag
  (CI is Linux) ([linux-tests](agents/tools/linux-tests/README.md));
  a change seen on phones also runs the end-to-end quick set and its area's specs, a phone bug fix adds one
  ([testing-e2e](agents/docs/development/testing-e2e.md)).
- **Clean output:** after a build or test run, `src/Sfe.Api/wwwroot` holds only the current build's files
  (`npm run build` cleans it by itself: [build](agents/docs/environment/build.md)).
- **Sample files:** media and documents that tests and tools use (png, mp3, mp4, swf, epub…) are committed in
  `tests/samples/` and copied, never made per run; a new sample, or a change to what makes one, updates them in the
  same commit with `agents/tools/samples/update-samples.mjs` ([test-samples](agents/docs/development/test-samples.md)).
- **User docs:** user-visible changes go in `docs/` with screenshots ([user-docs](agents/docs/development/user-docs.md)).
- **User texts:** every text a user reads (docs, hints, help, dialogs, toasts, error details) is written and
  rewritten with the `user-texts` skill: complete, natural sentences ([ui-texts](agents/docs/development/ui-texts.md)).
- **Rights:** every route names its right; new functions get one ([rights](agents/docs/features/rights.md)).
- **Scale:** millions of files; nothing proportional to a folder or the index per request
  ([scale](agents/docs/development/scale.md)).
- **Fully local:** no external URL in the client ([fully-local](agents/docs/development/fully-local.md)).
- **Git:** work is committed on the `edge` branch, merged into `main` when ready; messages `claude: <short summary>`;
  commit only when asked ([versioning-and-changelog](agents/docs/development/versioning-and-changelog.md)).
- **Readable code:** new and changed code keeps the size limits and rules of
  [readability](agents/docs/development/readability.md) (120-character lines, 60-line functions, one type per file…);
  a refactoring changes no behaviour and is committed apart from features and fixes.
- **Long runs:** a command expected to take more than 10 minutes runs in the background with a cron task reporting
  its progress every 30 minutes, deleted when it ends ([long-runs](agents/docs/environment/long-runs.md)).
- **This machine:** read `agents/local-machine-rules.md` first (specs, where temp files go, local paths); create it
  if missing, and add to it whatever you learn about this machine's environment. It is gitignored: anything true on
  any machine goes in the committed notes ([dev-machine](agents/docs/environment/dev-machine.md)).
- **Agent tools:** put any reusable helper (scripts, drivers, generators) in `agents/tools/<job>/` with a `README.md`,
  never only in the scratchpad; work output goes to a temp folder, not the repo.

## Index

### Architecture — `agents/docs/architecture/`

| Note | Covers | Code |
|---|---|---|
| [stack](agents/docs/architecture/stack.md) | technologies, external references | `Sfe.slnx` |
| [source-layout](agents/docs/architecture/source-layout.md) | **what each folder holds** (start here to find code) | `src/`, `tests/`, `build/` |
| [tenants](agents/docs/architecture/tenants.md) | libraries: one Core container per library, DI rules | `Sfe.Api/Tenancy/` |
| [sessions-and-pipeline](agents/docs/architecture/sessions-and-pipeline.md) | cookie session, request guard, middleware order, client redirects | `Sfe.Api/Security/`, `core/api.service.ts` |
| [client-routes](agents/docs/architecture/client-routes.md) | Angular routes, lazy loading, virtual directory | `src/Sfe.Web/src/app/` |
| [config-files](agents/docs/architecture/config-files.md) | appsettings files and source order | `Sfe.Api/appsettings*.json`, `Program.cs` |
| [app-version](agents/docs/architecture/app-version.md) | version at run time, in packages | `AppVersion`, `Directory.Build.props` |

### Development rules — `agents/docs/development/`

| Note | Covers | Code |
|---|---|---|
| [production-upgrades](agents/docs/development/production-upgrades.md) | migration paths, upgrade steps | `MigrationCoordinator`, `Core/Upgrades/Steps/` |
| [versioning-and-changelog](agents/docs/development/versioning-and-changelog.md) | version bumps, `CHANGELOG.md`, older majors in `changelog/` | `Directory.Build.props` |
| [database](agents/docs/development/database.md) | SQL Server and PostgreSQL migrations + SQLite path, schema, what differs per provider (`ModelDialect`) | `Core/Data/` |
| [postgres](agents/docs/development/postgres.md) | PostgreSQL, the third provider: version, schema `sfe`, migrations project, ICU collations (`sfe_nocase`, `sfe_path`), `LIKE` made `ILIKE` (`PostgresLike`), folder ranges, stored computed columns, dates, the suite on PostgreSQL (`SFE_TEST_POSTGRES`, `tests.sh`), measurements | `SfeDatabase`, `ModelDialect`, `Postgres*`, `src/Sfe.Core.Postgres/`, `agents/tools/postgres-check/` |
| [scale](agents/docs/development/scale.md) | paging, batches, snapshots | |
| [paths](agents/docs/development/paths.md) | root-relative paths, case | `Core/Paths/LibraryPaths` |
| [api-routes](agents/docs/development/api-routes.md) | minimal API conventions and gotchas | `Sfe.Api/Endpoints/` |
| [api-versioning](agents/docs/development/api-versioning.md) | `/api/v1`, what is breaking, old paths as aliases, problem `type` words (`ProblemTypes`), the OpenAPI baseline and the test refusing breaks (command to write it) | `Program.cs`, `ApiRoutes`, `ProblemTypes`, `OpenApiBaselineTests` |
| [code-style](agents/docs/development/code-style.md) | C# style | `.editorconfig` |
| [readability](agents/docs/development/readability.md) | readable code: size limits (lines, functions, files, templates), names, comments, per-language rules, refactoring existing code without changing behaviour, checking tools | `.editorconfig`, `agents/tools/readability/` |
| [readability-handover](agents/docs/development/readability-handover.md) | handover of the readability refactoring: where it stands, how to resume, checks per commit, patterns set, traps | `agents/tools/readability/` |
| [readability-refactoring-plan](agents/docs/development/readability-refactoring-plan.md) | plan: bringing existing code to the readability rules, phase by phase (starting numbers, checks per step, traps, final checks in CI) | `agents/tools/readability/` |
| [release-2.0-plan](agents/docs/development/release-2.0-plan.md) | plan: release 2.0 from the owner's ideas scratchpad, in one-session steps by phase (bugs, texts and menus, getting around, files, guidance, connections, sync, release), owner's decisions and defaults taken | |
| [account-recovery-plan](agents/docs/development/account-recovery-plan.md) | plan: e-mail addresses on accounts, mail sending (MailKit, queue), password reset by e-mail, administrators' resets (password change required, reset codes, second step set up again), defaults taken | `AccountRecovery`, `SecondSteps`, `access/account-editor.component.ts` |
| [namespaces](agents/docs/development/namespaces.md) | C# namespaces `Otools.Net.Sfe.*` (projects and assemblies keep `Sfe.*`), strings that keep the old text, old log-level keys | `LegacyLogCategories`, `agents/tools/namespace-rename/` |
| [bundle-size](agents/docs/development/bundle-size.md) | the client's initial download: budget, what is lazy (routes, `@defer` listing dialogs) and what stays eager, tools finding why a file is in it | `angular.json`, `listing-dialogs.component.ts`, `agents/tools/bundle-size/` |
| [frontend](agents/docs/development/frontend.md) | Angular conventions, CSS, icons, phone sheets (popups at the bottom on phones) | `src/Sfe.Web/src/`, `styles/phone-sheets.css` |
| [fully-local](agents/docs/development/fully-local.md) | no external resources | `ApiTests` |
| [security](agents/docs/development/security.md) | security rules, audit findings and status, attack vectors to test | `Sfe.Api/Security/`, `LibraryEndpoints` |
| [security-audit-2026-11](agents/docs/development/security-audit-2026-11.md) | second security audit: findings A1–A13 with their status (fixed / open) and possible fixes, what was and wasn't reviewed | `Sfe.Api/Security/`, `LibraryPaths`, `Ffmpeg`, `WindowsServiceSetup` |
| [security-audit-2026-12](agents/docs/development/security-audit-2026-12.md) | third security audit, for a server on the open internet: findings B1–B14 with their status (all fixed but A2, by decision), what was reviewed and attacked from outside, the checklist of settings for going online | `LocalVisitor`, `SecurityHeaders`, `SessionEndpoints`, `OutboundPolicy`, `docs/installation.md` |
| [file-operations](agents/docs/development/file-operations.md) | rules for changing library files (planned), moving folder rules with folders | `FolderRuleService.BeginMoveAsync` |
| [ui-texts](agents/docs/development/ui-texts.md) | texts users read: UK English, punctuation, tone, kinds of text (buttons, hints, toasts, errors), when to use `sfe-help`, the glossary of terms (and words not used); the manner of writing is the `user-texts` skill, candidates found by `agents/tools/texts/` | `settings-schema.ts`, `toasts.*`, `RightCatalog`, `shared/help.component.ts`, `.claude/skills/user-texts/` |
| [translations](agents/docs/development/translations.md) | texts marked for translation: why `@angular/localize` + `intl-messageformat`, `i18n` / `$localize` / `icu()` (ICU plurals), `translate="no"`, the English source file and its extraction, the test counting hard-coded template texts (baseline, writing it) | `core/i18n/`, `src/locale/`, `testing/template-texts.ts`, `agents/tools/i18n/` |
| [user-docs](agents/docs/development/user-docs.md) | what goes in `docs/`, README, OpenAPI | `docs/` |
| [testing](agents/docs/development/testing.md) | test rules and helpers | `tests/Sfe.Tests/Infrastructure/`, `src/testing/` |
| [testing-backend](agents/docs/development/testing-backend.md) | SQLite pool, ffmpeg tests, junctions, the suite on PostgreSQL | `tests/Sfe.Tests/` |
| [testing-client](agents/docs/development/testing-client.md) | Vitest/jsdom gotchas | `src/testing/setup.ts` |
| [testing-e2e](agents/docs/development/testing-e2e.md) | end-to-end tests: Playwright on phone-sized devices, touch, timing and stability helpers, gotchas | `tests/e2e/` |
| [test-samples](agents/docs/development/test-samples.md) | committed sample files (test media, docs library), keeping them up to date | `tests/samples/`, `agents/tools/samples/`, `TestSamples` |

### Environment — `agents/docs/environment/`

| Note | Covers |
|---|---|
| [commands](agents/docs/environment/commands.md) | build, test, run, migrations, packages |
| [long-runs](agents/docs/environment/long-runs.md) | runs over 10 minutes: background + cron progress report every 30 minutes |
| [build](agents/docs/environment/build.md) | client build inside MSBuild, theme-boot, stale `wwwroot` files cleaned after each build (`clean-output.mjs`), build errors, locked DLLs |
| [portable-build](agents/docs/environment/portable-build.md) | portable zip, AppImage, smoke tests |
| [docker](agents/docs/environment/docker.md) | the Docker image: stages, `/data` content root, environment, smoke test |
| [running-the-app](agents/docs/environment/running-the-app.md) | the app on a scratch library |
| [visual-check](agents/docs/environment/visual-check.md) | headless Edge screenshots and clicks |
| [docs-screenshots](agents/docs/environment/docs-screenshots.md) | regenerating `docs/images/` |
| [battery-probe](agents/docs/environment/battery-probe.md) | requests, timers, CPU of an open page on a phone (headless) |
| [dev-machine](agents/docs/environment/dev-machine.md) | the gitignored `agents/local-machine-rules.md` (each machine's specs, temp folder, paths): what goes in it, keeping it current; Windows gotchas |
| [line-endings](agents/docs/environment/line-endings.md) | LF/CRLF, Git Bash pitfalls, git warnings |

### Features — `agents/docs/features/`

| Note | Covers | Code |
|---|---|---|
| [rights](agents/docs/features/rights.md) | adding a right, how rights are evaluated | `Core/Access/RightCatalog`, `RightsEvaluator`, `core/rights.ts` |
| [connections](agents/docs/features/connections.md) | external storage: model, levels, who may use one (`ConnectionAccess`), credentials, sign-in, management, the client's place (`?c=`), audit lines, **open decisions (defaults taken)**, gotchas | `Core/Connections/`, `ConnectionCredentials`, `app/connections/`, `connection-pages.ts` |
| [connection-files](agents/docs/features/connection-files.md) | a connection's files: browse (snapshots), raw, zips, gates and waits, problem types, create / rename / delete / move inside, uploads, properties | `ConnectionFileEndpoints`, `ConnectionWriteEndpoints`, `ConnectionUploadEndpoints`, `RemoteListings` |
| [connection-providers](agents/docs/features/connection-providers.md) | adding a provider: `IConnectionProvider` / `IRemoteStorage`, `FakeStorageTests` as the contract, capabilities, error kinds, `OutboundPolicy`, `RemotePaths` | `Core/Connections/`, `FakeProvider` |
| [connection-index](agents/docs/features/connection-index.md) | the index of connection files: tables, sync (folder by folder, resumable, change cursor, reset by id), listings from the index (`NameKey`), search and Everywhere, tags, measurements (local and on a real Dropbox), gotchas | `Connections/Indexing/`, `ConnectionIndexEndpoints`, `ConnectionSearchEndpoints`, `ConnectionTagEndpoints`, `library/everywhere/` |
| [connection-previews](agents/docs/features/connection-previews.md) | previews of connection files: server-wide cache (keys, limits, eviction, sweep), content cache downloads, ffmpeg on cached media only (`MediaSniffer`), provider thumbnails in batches, width/height/duration on rows, viewer and player formats that work | `Connections/Previews/`, `ConnectionPreviewEndpoints`, `ConnectionStreamingEndpoints`, `connection-settings.ts` |
| [connection-trash](agents/docs/features/connection-trash.md) | deletes on connections: providers without a trash delete for good (owner's decision), per provider table, what the provider steps do, options weighed | `ConnectionWriteEndpoints`, `ProviderCapabilities.OwnTrash` |
| [google-drive](agents/docs/features/google-drive.md) | Google Drive (reads so far): REST without the SDK, client ID + required secret, redirect sign-in, access tokens kept, the tree (My Drive, Shared drives), paths resolved to ids and kept, names of duplicates and of `/` (`[~id]`), pages cut between names, errors, the fake | `Connections/GoogleDrive/`, `FakeGoogleDrive`, `agents/tools/google-drive-check/` |
| [webdav](agents/docs/features/webdav.md) | WebDAV: no package, sign-in by address + name + password (https only, Basic), private addresses only by configuration, `PROPFIND` read in a stream, the one redirect followed, names placed before writes, deletes for good, uploads kept on the server's disk until one `PUT` (`SpooledUploads`), body idle limit (`OutboundBody`), the fake | `Connections/WebDav/`, `SpooledUploads`, `FakeWebDav`, `agents/tools/webdav-check/` |
| [nextcloud](agents/docs/features/nextcloud.md) | Nextcloud: a kind on the WebDAV code (`WebDavCredentials.Server`), sign-in by server address + app password (account id from OCS `cloud/user`, any address of the server taken), `oc:fileid` ids, `oc:permissions` read-only items, previews (`core/preview`), its trash, why no Login Flow v2 / chunked uploads / hash, the fake, the live check in Docker | `Connections/Nextcloud/`, `FakeWebDav.Nextcloud.cs`, `agents/tools/nextcloud-check/` |
| [sftp](agents/docs/features/sftp.md) | SFTP: SSH.NET, the shared `FileServers/` layer (session seam, storage, uploads into a partial file at offsets), sign-in by password or private key (pasted, lines rebuilt), the server's key shown on the first try and typed back, kept and compared, the session pool (reuse per credentials, `SessionsPerServer` per account) and recovery of lost connections, addresses resolved by SFE (`AddressesOfAsync`), links, the fakes, the live check in Docker (OpenSSH, SFTPGo; rclone dropped) | `Connections/Sftp/`, `Connections/FileServers/`, `FakeSftp`, `FakeFileServer`, `agents/tools/sftp-check/` |
| [ftp](agents/docs/features/ftp.md) | FTP / FTPS: FluentFTP on the shared `FileServers/` layer, explicit TLS by default (`ftps://` implicit, plain FTP only when ticked: the `Check` sign-in field), certificates trusted for the name typed or shown on the first try and typed back, passive to the control address only (EPSV / PASVEX), one command per session, a ranged read closes its session, items without MLST (CWD, SIZE, PWD for links), the fake, the live check in Docker (SFTPGo, vsftpd) | `Connections/Ftp/`, `FakeFtp`, `agents/tools/ftp-check/` |
| [dropbox](agents/docs/features/dropbox.md) | Dropbox: the SDK, rule hosts, scopes, app key / secret, PKCE, error mapping, temporary links, upload sessions, content hash, manual check list | `Connections/Dropbox/`, `agents/tools/dropbox-check/` |
| [transfers](agents/docs/features/transfers.md) | copy / move between the library and a connection (or two, or within one that can't copy itself): route, jobs, streaming, verification, retry, task history, trash default | `Core/Transfers/`, `TransferEndpoints`, `place-transfers.ts` |
| [sync-research](agents/docs/features/sync-research.md) | sync before building it (7.1): rclone, Syncthing, rsync and others against SFE transfers (choice confirmed), design inputs for saved sync jobs (deletes last, delete guards, dry run, the job's record of what it wrote, dates unreliable) | `Core/Transfers/` |
| [sync-jobs](agents/docs/features/sync-jobs.md) | saved sync jobs: tables (`SyncJobs`, `SyncRecords`: what a job wrote, per folder), right `sync.manage`, `api/sync-jobs`, a run (folder by folder, copy / replace / adopt / conflict by the record, trash or the for-good tick), mirror (deletes kept in a file, done after the walk; guards), name patterns left out, dry run (its list paged by byte offset), task-history runs, schedules (run as the job's owner by a request of no client, refusals as failed runs), the page (folder pickers, kept folders, dry run list, Schedule), gotchas | `Core/Sync/`, `SyncJobEndpoints`, `ScheduledSyncRuns`, `app/sync/` |
| [connection-folder-rules](agents/docs/features/connection-folder-rules.md) | folder rules inside connections: twin table, `ConnectionPolicies`, enforcement before provider calls, management, rules following moves, provider ids | `ConnectionRuleService`, `ConnectionPolicies`, `ConnectionMoves`, `folder-rules-source.ts` |
| [access-tokens](agents/docs/features/access-tokens.md) | personal access tokens (`Authorization: Bearer`): model, format and hash, authentication, session-only routes, rights limits, jobs stopped when revoked, throttle, audit lines, pages, settings, known gaps | `AccessTokens`, `AccessTokenAuthentication`, `SessionOnlyRoutes`, `JobToken`, `app/tokens/` |
| [right-kinds](agents/docs/features/right-kinds.md) | Read/Write rights, `AtFolder`, `kind:write`/`folder:write`, read-only switches | `RightCatalog`, `access-parts.ts` |
| [item-access](agents/docs/features/item-access.md) | read-only or writable shown: the listing's reason (SFE switches, rights, folder rule, link, disk), the disk probe without writing (kept 30 s per folder), files the disk marks read-only, the Read only chip and item locks, Properties' Access section, menus greyed by the disk, gotchas | `ListingAccess`, `ItemAccessReport`, `DiskWrites`, `ReadOnlyReason`, `library/read-only.ts`, `files/access-texts.ts` |
| [folder-access](agents/docs/features/folder-access.md) | per-folder permissions: model, policy, rules, enforcement, management card | `FolderPolicy`, `FolderRuleService`, `FolderChecks`, `folder-access.component.ts` |
| [accounts](agents/docs/features/accounts.md) | sign-in directories, space administrators | `Core/Access/`, `app/access/`, `app/account/` |
| [mail](agents/docs/features/mail.md) | sending e-mail: MailKit 5, `Sfe:Mail` / `mail.*` server settings (password and folder configuration only), checks per value vs `Problem()`, STARTTLS required by `Auto`, failures permanent or not, the queue and its worker, folder transport, the protected SMTP password | `Core/Mail/`, `MailWorker`, `MailPasswordProtection`, `settings/tabs/mail-settings.ts` |
| [setup](agents/docs/features/setup.md) | setup code (configured / generated), first administrator | `SetupService`, `GeneratedSetupCode`, `app/account/` |
| [local-start](agents/docs/features/local-start.md) | browser at start, `--no-browser`, startup logo and `--no-logo`, `--help`, setup without code through the setup link, fast sign-in | `BrowserLauncher`, `StartupLogo`, `CommandLine`, `LocalVisitor`, `LocalSetupLink`, `FastSignIn` |
| [installation-page](agents/docs/features/installation-page.md) | root, Urls, ffmpeg, "use https only" from the web | `Maintenance/InstallationSettings` |
| [exposure-check](agents/docs/features/exposure-check.md) | how the server is exposed to the internet: items, levels, flags from requests, the unannounced proxy (a proxy without forwarding headers), the overview's card and checklist item, adding an item | `ExposureCheck`, `UnannouncedProxy`, `ExposureNotes`, `admin/exposure/` |
| [server-modes](agents/docs/features/server-modes.md) | Local / External mode: `Sfe:Mode`, locks, switch rules; Local limits (this computer, administrators, no visitors), `local-only` page; the feature × mode matrix (in the user docs), the mode badge, settings greyed in the other mode (`onlyIn`) | `ServerModes`, `InstallationSettings`, `RequestGuard`, `SfeSession`, `local-only-page.component.ts`, `core/server-modes.ts` |
| [update-migration](agents/docs/features/update-migration.md) | version check and update page after an upgrade | `MigrationCoordinator`, `app/migration/` |
| [backups](agents/docs/features/backups.md) | backup zip, download links | `BackupSources`, `Core/Backup/` |
| [settings-new-key](agents/docs/features/settings-new-key.md) | adding a setting (options, schema, level, right) | `SfeOptions`, `EditableSettings`, `settings-schema.ts` |
| [settings-levels](agents/docs/features/settings-levels.md) | environment/server/library/user layers, locks, saving | `Core/Settings/`, `app/settings/` |
| [admin-page](agents/docs/features/admin-page.md) | administration sections, overview, sub-pages, moved pages, phones | `app/admin/` |
| [admin-search](agents/docs/features/admin-search.md) | search box of the administration page | `admin-search.ts` |
| [wizards](agents/docs/features/wizards.md) | the wizard framework: definition, registry (lazy), the `wizard?id=` page, shell, step context, checks with `validateOnly`, the harness; **adding a wizard**; the new-space wizard | `app/wizards/`, `testing/wizard-harness.ts` |
| [getting-started](agents/docs/features/getting-started.md) | the getting-started checklist of the administration overview: items, who sees them, when each is done, wizards by registry id, hiding | `GettingStarted`, `admin/getting-started/` |
| [listing-page](agents/docs/features/listing-page.md) | listing state, navigation, dialogs, infinite scroll | `app/library/`, `LibraryBrowser` |
| [position-restore](agents/docs/features/position-restore.md) | scroll restore, same-URL reloads | `items/listing-position.ts` |
| [folder-navigation](agents/docs/features/folder-navigation.md) | up / previous / next folder | `LibraryBrowser.Siblings` |
| [folder-covers](agents/docs/features/folder-covers.md) | folder cards with pictures | `LibraryBrowser.Covers`, `CoversService` |
| [location-bar](agents/docs/features/location-bar.md) | compact sticky location bar | `app/library/location/` |
| [scroll-progress](agents/docs/features/scroll-progress.md) | position counter in the listing | `ScrollProgressComponent` |
| [scrollbar-gutter](agents/docs/features/scrollbar-gutter.md) | stable scrollbar gutter | `styles/base.css` |
| [quick-links](agents/docs/features/quick-links.md) | each user's quick links | `QuickLinkService`, `app/library/quick-links/` |
| [dashboard](agents/docs/features/dashboard.md) | the dashboard page: widget registry (lazy cards), fixed-column layout, the start page setting and its guard (first navigation, fresh entry only) | `app/dashboard/`, `StartPage` |
| [recent-files](agents/docs/features/recent-files.md) | each account's last 50 files opened per space: recorded by `reportView`, `api/me/recent-files`, following renames, the dashboard card | `RecentFileService`, `RecentFileEndpoints`, `recent-files-widget.component.ts` |
| [home-folder](agents/docs/features/home-folder.md) | each account's home folder per space: own choice over a group's default (`{user}`), never created, the sidebar's Home, Set as home folder, following renames | `HomeFolderService`, `HomeFolderEndpoints`, `app/library/home-folder/` |
| [tags](agents/docs/features/tags.md) | tag model, tag dialogs, picker | `Core/Tagging/`, `app/tags/` |
| [scope-tagging](agents/docs/features/scope-tagging.md) | tagging a whole folder or search | `ScopeTagger`, `ScopeTagsDialog` |
| [default-tags](agents/docs/features/default-tags.md) | default tags of folders: given to files entering the tree (scan, new, upload, copy, move), trash, chips | `FolderDefaultTags`, `DirectoryIndexer.NewEntry`, `ScopeTagsDialog` |
| [search-terms](agents/docs/features/search-terms.md) | query language, negation rule, quirks | `Core/Search/` |
| [search-sort](agents/docs/features/search-sort.md) | sorts, keyset cursors, match count | `FileSearchService` |
| [search-explain](agents/docs/features/search-explain.md) | live wording of the query | `library/search-explain/` |
| [search-history](agents/docs/features/search-history.md) | last searches per browser | `search-history.service.ts` |
| [indexing](agents/docs/features/indexing.md) | scans, removing folders from the index, scan as you go (a folder listed is indexed in the background) | `Core/Indexing/`, `ListingIndexer` |
| [resolution](agents/docs/features/resolution.md) | width/height, HR/LR marks, `w:`/`h:`/`r:` | `MediaDimensions`, `Core/Search/` |
| [duration](agents/docs/features/duration.md) | durations, badges, `d:` | `MediaDimensions`, `DirectoryIndexer` |
| [folder-exclusions](agents/docs/features/folder-exclusions.md) | folders kept out of scans (index frozen), trickplay, thumbnails: lists, right `index.exclude`, chip, dialog | `FolderExclusions`, `ScanEndpoints`, `folder-exclusions.dialog.ts` |
| [not-indexed-marks](agents/docs/features/not-indexed-marks.md) | fading files not in the index | `AttachIndexDataAsync`, `styles/items.css` |
| [thumbnails](agents/docs/features/thumbnails.md) | thumbnail cache, previews, caching headers | `Core/Thumbnails/`, `PreviewsService` |
| [trickplay](agents/docs/features/trickplay.md) | timeline sheets, passes | `Core/Trickplay/`, `TrickplayWorker` |
| [hover-preview](agents/docs/features/hover-preview.md) | trickplay on hover / hold | `TrickplayHoverService` |
| [animated-hover](agents/docs/features/animated-hover.md) | large animated images played on hover | `ImageAnimation`, `AnimatedHoverService` |
| [picture-zoom](agents/docs/features/picture-zoom.md) | pictures in the viewer: actual size, drag, two-finger pinch (@use-gesture) | `library/viewer/viewer.component.ts` |
| [video-player](agents/docs/features/video-player.md) | shared player, size, cinema mode | `app/player/` |
| [video-streams](agents/docs/features/video-streams.md) | ffmpeg conversion while playing | `Core/Streaming/` |
| [external-player](agents/docs/features/external-player.md) | external player links, file tokens | `FileLinks`, `PlayerOptions` |
| [data-server](agents/docs/features/data-server.md) | serving files from another server | `DataServerUrl` |
| [copy-paths](agents/docs/features/copy-paths.md) | copying full server paths | `CopyPathService` |
| [theme](agents/docs/features/theme.md) | light/dark before first paint | `theme-boot.ts`, `ThemeService` |
| [picture-editor](agents/docs/features/picture-editor.md) | browser edits, server saves (a new file, or over the original through `FileContent`), picture addresses re-fetched after a save | `app/editor/`, `Core/Editing/`, `EditorEndpoints` |
| [text-viewer](agents/docs/features/text-viewer.md) | format registry, text files in the viewer (CodeMirror), Open as text, large files in parts, Follow, encodings, positions, `api/files/text` | `app/formats/`, `TextCodec`, `TextEndpoints` |
| [text-editor](agents/docs/features/text-editor.md) | editing and saving text files: rights (Replace rule), versions (412), previous version in the trash, encodings, unsaved-changes guards | `text-session.ts`, `FileContent.OverwriteAsync`, `TextEndpoints` |
| [reading-preferences](agents/docs/features/reading-preferences.md) | reading settings of text (profiles, "Aa" panel, bundled fonts, reader themes), the `view?path=` page | `app/formats/reading/`, `view-page.component.ts`, `reader.css` |
| [markdown-viewer](agents/docs/features/markdown-viewer.md) | Markdown rendered safely (markdown-it + DOMPurify), links and images rewritten, outline, source / split | `app/formats/markdown/` |
| [json-viewer](agents/docs/features/json-viewer.md) | JSON as a tree (jsonc-parser: order and numbers as written, comments), filter, paths, source / split, Format | `app/formats/json/` |
| [csv-viewer](agents/docs/features/csv-viewer.md) | CSV / TSV as a table (papaparse), sort, filter, header, separator; virtual rows (`VirtualRows`) | `app/formats/csv/`, `formats/virtual-rows.ts` |
| [subtitles-viewer](agents/docs/features/subtitles-viewer.md) | SRT / VTT cues (media-captions), Play in the video next to them, Shift times, `api/files/text/video` | `app/formats/subtitles/`, `Core/Files/Subtitles` |
| [pdf-viewer](agents/docs/features/pdf-viewer.md) | PDF with pdf.js bundled (worker, cmaps, fonts served by the app; CSP: no wasm), find, zoom, outline, dark pages | `app/formats/pdf/`, `angular.json` |
| [epub-reader](agents/docs/features/epub-reader.md) | EPUB with epub.js: page, two pages or scroll; the book's files served by the app (`api/files/epub`), reading preferences on its pages | `app/formats/epub/`, `EpubEntries`, `EpubEndpoints` |
| [flash-viewer](agents/docs/features/flash-viewer.md) | Flash movies (`.swf`) played by Ruffle (bundled; why Ruffle) in a frame of no origin (`FlashPolicy`), flash links to the movie's folder, `Player:Flash` | `app/formats/flash/`, `public/flash/`, `FlashLinks`, `FlashEndpoints` |
| [overflow-menus](agents/docs/features/overflow-menus.md) | narrow screens: rows of buttons on one line with a "⋯" for those that don't fit (right to left, what stays per screen), target sizes, other phone layouts, checking tools | `menus/overflow-row.ts`, `styles/overflow.css` |
| [context-menu](agents/docs/features/context-menu.md) | the app's one right-click menu: targets, which menu where, browser menu kept (Shift, text), keyboard, Open in new tab | `menus/context-menu.ts`, `ItemMenu`, `FolderMenu` |
| [new-folder-and-rename](agents/docs/features/new-folder-and-rename.md) | new folder, rename, item menu, F2 / Shift+N | `FileOperations`, `FileEndpoints`, `app/files/` |
| [trash](agents/docs/features/trash.md) | delete, trash, restore, purge task, links as links | `Trash`, `FileTree`, `app/files/delete.dialog.ts` |
| [previous-versions](agents/docs/features/previous-versions.md) | a file's versions kept in the trash when saved over: listed, opened, restored as a copy or over the file, rights, following renames | `PreviousVersions`, `VersionEndpoints`, `files/versions.dialog.ts` |
| [undo](agents/docs/features/undo.md) | Ctrl+Z and the ⋮ menu's Undo: the tab's history of actions (20), entries shared with the toasts' Undo, actions on a place undone only there, new folders / files and copies to the trash unless changed since | `UndoHistory`, `MadeUndo`, `app.ts` |
| [help](agents/docs/features/help.md) | help inside the app: `docs/` built into the server, `api/help` (index of titles and headings, files; who may read it, before the setup too), the `help` page (Markdown viewer, links kept in the help, search, contents), Help in the ⋮ menu, the admin pages' "?" (`ADMIN_HELP`) | `HelpDocs`, `HelpEndpoints`, `app/help/` |
| [notifications](agents/docs/features/notifications.md) | the notification centre: every toast kept per browser, account and space (200, 30 days), levels, unread rule, actions kept as links, the bell; task runs that ended told through the change feed (starter in memory, `since`), link to one run | `Notifications`, `ToastService`, `notifications/`, `TaskEndings`, `TaskNotices` |
| [move-and-copy](agents/docs/features/move-and-copy.md) | move/copy jobs, name clashes (replace, skip, keep both, merging folders), clipboard, drops, operations panel | `FileJobs`, `FileJobAccess`, `app/files/file-transfers.ts` |
| [uploads](agents/docs/features/uploads.md) | resumable chunked uploads, folder uploads, desktop drops, admin list | `Uploads`, `UploadEndpoints`, `app/files/uploads.ts` |
| [archives](agents/docs/features/archives.md) | several files or a folder downloaded as one streamed zip, one-time links | `Archives`, `ArchiveEndpoints`, `ArchiveLinks`, `app/files/downloads.ts` |
| [archive-viewer](agents/docs/features/archive-viewer.md) | exploring archives in the viewer: `api/files/explore` routes, catalog store (build queue, eviction), the virtual table, `isExplorable`, entries shown in place (`FILE_SOURCE`) | `ExploreEndpoints`, `ArchiveCatalogs`, `app/formats/archive/` |
| [compression](agents/docs/features/compression.md) | zips made in the library: our `ZipWriter` (levels 0–9, Zip64, AES-256 AE-2), the job (gate, partial file, rights, free space), `api/files/jobs/compress`, Compress… | `ZipWriter`, `Archives.CompressAsync`, `FileJobs.CompressAsync`, `files/compress.dialog.ts` |
| [archive-extraction](agents/docs/features/archive-extraction.md) | extracting archives: one pass in archive order, names and bombs left out, the job (partial folder, placing, password), `api/files/jobs/extract`, Extract… | `ArchiveExtractor`, `FileJobs.ExtractAsync`, `files/extract.dialog.ts` |
| [archive-reading](agents/docs/features/archive-reading.md) | reading zip/7z/rar/tar without unpacking: formats by bytes, hostile entry names, zip directory reader, bounded entry streams, catalogs (SQLite) for millions of entries and deep trees, measurements (`agents/tools/archives/`) | `Core/Files/Compression/` |
| [properties](agents/docs/features/properties.md) | properties sheet, folder totals and disk counts, checksums | `Properties`, `PropertyJobs`, `PropertyEndpoints`, `app/files/properties.dialog.ts` |
| [batch-rename](agents/docs/features/batch-rename.md) | several items renamed at once: find/replace, numbered, preview, undo | `app/files/batch-rename.dialog.ts` |
| [storage-usage](agents/docs/features/storage-usage.md) | space used and free: the library's disk (`GetDiskFreeSpaceEx` / `statvfs`), a connection's account, server cache, the sidebar's bar (levels, refresh), the trash's total | `DiskSpace`, `StorageEndpoints`, `StorageUsageCache`, `library/sidebar/storage-bar.component.ts` |
| [change-feed](agents/docs/features/change-feed.md) | folders changed elsewhere told to open listings (SSE), refresh in place | `LibraryBrowser.FolderChanged`, `ChangeEndpoints`, `change-feed.service.ts` |
| [partial-files](agents/docs/features/partial-files.md) | files and folders being written (`.sfe-partial`): who writes them (copies too: why a partial then a rename), left out of scans, their progress (`ItemsBeingWritten`, the feed's `writing` event, the bar), marked and not opened in listings, short menu | `LibraryPaths.IsPartial`, `PartialItems`, `ItemsBeingWritten`, `files/partial-files.ts`, `files/writing-progress.ts` |
| [file-names](agents/docs/features/file-names.md) | names refused, keep-both names, portable names | `Core/Files/FileNames` |
| [work-folder](agents/docs/features/work-folder.md) | `.sfe` at the root or the server's data folder; the reserved name | `WorkFolder`, `LibraryPaths.TryResolve` |
| [selection-and-keys](agents/docs/features/selection-and-keys.md) | selecting files and folders, the selection bar, arrow keys | `ListingStore`, `listing-keys.ts` |
| [path-moves](agents/docs/features/path-moves.md) | index rows, settings, schedules, quick links, caches following a rename | `PathMoves` |
| [keep-alive](agents/docs/features/keep-alive.md) | network library folders pinged so file servers keep the session: modes, detection, timeouts, logs, status page, Ping now | `Core/KeepAlive/`, `KeepAliveWorker`, `KeepAliveEndpoints`, `keep-alive-status.component.ts` |
| [background-tasks](agents/docs/features/background-tasks.md) | jobs, run history, run logs | `Core/Tasks/`, `app/tasks/` |
| [schedules](agents/docs/features/schedules.md) | task schedules | `TaskScheduleService`, `ScheduleCalculator` |
| [logs](agents/docs/features/logs.md) | server log: capture, files, search, rights | `Core/Logs/`, `AuditLogWorker`, `app/logs/` |
| [missing-files](agents/docs/features/missing-files.md) | missing tagged files, relink | `Core/FileTracking/` |
| [duplicates](agents/docs/features/duplicates.md) | duplicate groups and removal | `DuplicateFinder`, `DuplicateRemover` |
| [similar-videos](agents/docs/features/similar-videos.md) | video fingerprints and matching | `VideoFingerprint`, `VideoMatcher` |
| [system-info](agents/docs/features/system-info.md) | System › About, Playback › Video streams | `api/system/info` |
| [client-library](agents/docs/features/client-library.md) | the C# package `Sfe.Client`: facade over its own JSON calls, `Raw` (Kiota) for the rest, errors, retries, jobs, uploads, search, tags, connections, public API snapshot, sample, packing | `src/Sfe.Client/`, `tests/Sfe.Client.Tests/`, `samples/Sfe.Client.Sample/` |

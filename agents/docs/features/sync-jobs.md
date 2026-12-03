# Sync jobs

Code: `src/Sfe.Core/Sync/` (`SyncJobStore`, `SyncJobChecks`, `SyncRunner`, `SyncRun`, `SyncDecision`, `SyncRecords`,
`SyncProgress`, `SyncSummary`; mirror and dry run: `SyncDeleteScan`, `SyncDeletePass`, `SyncGuards`,
`SyncExclusions`, `SyncLines`, `SyncFiles`), entities `Data/Entities/Sync/` (`SyncJob`, `SyncRecord`),
`Data/SyncModel.cs`; Api `SyncJobEndpoints`, `SyncJobContracts` (`SyncJobView`), `SyncRouteServices`, `SyncServices`,
`SyncRunQuery`, `SyncDryRunQuery`, `SyncDryRunPage`; schedules: Core `IScheduledSyncRuns`, Api `ScheduledSyncRuns`,
`SyncRefusals`, `TaskSchedule.JobId`; shared with transfers: `TransferOpening` (sides, `HasTrash`),
`TransferFilePlacer`, `TransferSignIns`, `ITransferEndpoint.DeleteAsync`. Tests: `SyncJobStoreTests`,
`SyncJobRouteTests`, `SyncMirrorRouteTests`, `SyncScheduleRouteTests`, `SyncExclusionsTests`, `SyncGuardsTests`,
`SyncLinesTests` (helper
`SyncJobsApi`). Client: `app/sync/` (`SyncJobsComponent`, `SyncJobEditorComponent`, `SyncDryRunComponent`,
`sync-texts.ts`, `sync.spec.ts`), models `core/models/sync.models.ts`, styles `styles/sync.css`; user docs
`docs/administration/background-tasks.md#sync-jobs`. Why on transfers and not rclone: [sync-research](sync-research.md).
Built in steps 7.2a1–a3 and 7.2b of the [release 2.0 plan](../development/release-2.0-plan.md).

## Model

- `SyncJobs` (library database): name, source and target (`*ConnectionId` null = the library, `*Path` relative to the
  place's root), `Mode` (`Copy`, `Mirror`), `ForGoodAllowed`, `Exclusions` (patterns, one per line),
  `DeleteLimitPercent` (null: 50), `DeleteLimitCount` (null: none), `LastSourceFiles` (the source's files at the last
  full run), `OwnerId`, `LastRun`, `LastSummary`. At most 100 per space. Words checked in `SyncJobChecks`: paths
  normalised by the place's rules, the two folders not one inside the other in the same place (case ignored, the root
  holds all), patterns (100, 200 characters, no `\`), limits (1–100 %, count ≥ 0). The mirror's four columns came in
  7.2a2 (migration `SyncMirror`, nullable: SQLite adds them; tested by dropping them).
- Files of a job (`SyncFiles`): `{Thumbnails:CacheDirectory}/sync/{job id}/`: `deletes.jsonl` (a mirror run's, deleted
  at its end), `dry-run.jsonl` (the last dry run's list) and `dry-run.json` (its end: written last, missing while it
  runs). Any change of the job forgets the dry run; deleting the job deletes the folder.
- `SyncRecords`: what the job wrote, one row per file: `Folder` (relative to the job's folders, the same on both sides)
  + `Name` (the source's spelling), the source as read (size, date, hash) and the target as written (size, date,
  hash). Index `(JobId, Folder)`: a run reads one folder's rows at a time. Changing a job's places deletes its rows;
  deleting the job too. Records of a folder gone from the source stay (harmless: the next copy there compares
  again); those of files gone from a walked folder are deleted.
- SQL Server migration `SyncJobs`; SQLite gets the tables from `DatabaseSchema` (tested by dropping them).
- Right `sync.manage` (`TaskRights`, since 17: Administrators of existing spaces get it). The routes also need
  `files.copy` (and `connections.use` with a connection), as a transfer does.

## A run

- `POST api/sync-jobs/{id}/run`: the places checked again as at save (`TransferOpening.CheckAsync`: source read,
  target written, its folder rules), a target connection without a trash (`ProviderCapabilities.OwnTrash` false)
  needs `ForGoodAllowed` (400 `forGoodAllowed` otherwise, at save too), then the sides opened for the run (it
  disposes them) and `SyncRunner.Start`. One run per job (409 `job-running`; the job can't be changed or deleted
  meanwhile). Followed through `GET api/sync-jobs/{id}` (`run`: counts, first 100 problems, folder, bytes);
  `POST …/cancel` stops after the current file.
- `SyncRun` walks the source depth first, folder by folder: the source folder's items, the target's (none when the
  run just made it) and the records of that folder are held, nothing more. Per file `SyncDecision.Decide`:
  - nothing at the target: **copy**; a folder there: **conflict**;
  - no record: the same file (size, and hash when both sides give the same kind) is **adopted** (recorded, not
    written), else **replaced**;
  - with a record: the target no longer as written (size, hash when both have one, else date ± 2 s) is a **conflict**
    (left alone, told) unless it is now the same as the source (adopted); the source as read last time is
    **unchanged**, else **replaced**.
  Replace = the target's `RemoveForReplaceAsync` (its trash) then the write. Writes go through `TransferFilePlacer`
  (size limit into connections, free space, `TransferFileWriter` verification, indexing, tags carried).
- Left out at both sides: partial files (`.sfe-partial`, silently) and the job's patterns (`SyncExclusions`: no `/`
  = a name at any depth, with `/` = a path from the job's folders; `*`, `?`, `**`; case ignored; regexes built
  with `NonBacktracking`). Excluded source items are counted (`excluded`), never walked; excluded target items are
  never deleted.
- A subfolder of the source with a file of its name at the target is a conflict; any other failure of a file or
  folder is counted and the walk goes on. The job's own folders missing, or an ended sign-in (the connections
  marked), stop the run.
- Each run is one task-history run (`BackgroundTaskKind.Sync`, `Path` = the job's name, the trigger and schedule
  from `SyncStart`; not in the task list; `Cancel` of the kind does nothing). Its end goes to the change feed as
  other tasks' (`TaskEndings`): to the account that pressed Run, a failure to those with `tasks.view`
  ([notifications](notifications.md#task-runs-that-ended-step-45b); message `sync` in `taskEndedMessage`). Its
  summary (`SyncSummary`) is also kept as the job's `LastSummary`. The run's progress is its own (`SyncProgress`), not
  a file job of the board: a run may touch millions of files, and the board keeps every item's result. A `JobRun` of
  no board still counts its bytes and carries the access for the writer.

## Schedules

- A schedule of task `Sync` names its job (`TaskSchedules.JobId`, nullable: SQL Server migration `SyncSchedules`,
  SQLite adds it); `TaskScheduleInput.JobId` / `TaskScheduleView.JobId`, and the view's `Path` is the job's name now
  (read at each list). Saving one needs the job to exist (400 `jobId`) and, in `TaskEndpoints`, `sync.manage` on top
  of `tasks.schedule` (400 `task`). Deleting the job deletes its schedules (`SyncJobStore.DeleteAsync`).
- When one comes due, `TaskScheduleService` calls `IScheduledSyncRuns` (registered per library by `TenantHost`,
  optional: absent in Core tests, then skipped). `ScheduledSyncRuns` makes a request of no client for the job's
  owner in that library (`DefaultHttpContext` with the owner's id and the tenant claim, `TenantRequestServices`, the
  `IHttpContextAccessor` set for the call then cleared) and calls the run route's own `StartRunAsync`: the same
  checks and the same sides, with the owner's rights. The owner is checked first (`CurrentAccess` of no account
  would be a visitor's, in the default space): gone, disabled, out of the space, or without `sync.manage` refuses.
- What the route registers for disposal with its answer (`Response.RegisterForDisposeAsync`) is kept by a
  response feature of its own and disposed once the run has started.
- Started → nothing more; 409 `job-running` → `AlreadyRunning` (recorded skipped by the loop); any other answer is
  a failed run of the history, "Not run. " + the reason (`SyncRefusals`: the problem's detail, the first
  validation message, or a sentence for 404 / 403), told by the change feed to those who see the tasks.
- A scheduled run never dry-runs nor lets deletes past the guards.
- `SyncJobView.Schedules` (count) and `NextRun` (soonest of its schedules' next runs): the page shows "Next run …"
  and a link to Background tasks › Schedules (changed, turned off, deleted there). **Schedule** on a job opens
  `ScheduleFormComponent` under it with `draft.job` (the form shows the job's name instead of the task list; the
  Schedules tab's form shows it from the view's `path`).

## Mirror

- While walking, each target folder listed (not one the run made) is compared with its source folder by the
  target's rule for case (`SyncDeleteScan`): what the source lacks and isn't left out is written to `deletes.jsonl`
  (`SyncDeletion`: target path, relative path, files, bytes), never held in memory. A folder to delete is walked
  to count its files; one holding an item left out stays and its other items are written one by one.
- After the walk, `SyncGuards.Held` (on `SyncTally`: source files, target files seen, files to delete, source
  incomplete): a source folder whose listing failed always holds the deletes (`SourceListAsync` marks it; a target
  failure only drops that folder's deletes); unless `allowDeletes`: no source files while `LastSourceFiles` > 0,
  more than `DeleteLimitCount`, or (from `ShareFrom` = 10 files) more than the percent of the target files seen.
  Held deletes make a real run **Failed** with "Nothing was deleted: …" in the summary.
- `SyncDeletePass` reads the file back, looks at each item again (gone, or a file now a folder: left), deletes it
  through `ITransferEndpoint.DeleteAsync` (library: as a replace, delete right throughout and the trash; connection:
  `files.delete` and folder rules, the provider's trash or for good, tags and folder rules forgotten) and forgets
  the records under a deleted folder (`ForgetFolderAsync`). Deleted files counted (`deleted`, a folder's files).
- `LastSourceFiles` is written only by a run that walked everything with no deletes held (a source found empty
  must not become the next measure); new places set it back to null.

## Dry run

- `POST …/run?dryRun=true`: the same walk; no folder made, no file written or recorded (adopted files only
  counted). Copy, replace, delete and conflict lines go to `dry-run.jsonl` (`SyncListItem`); the guards are
  evaluated and said ("The deletes would be held: …"). Its summary goes to the task history and `dry-run.json`, not
  to the job's `LastRun` / `LastSummary`.
- `GET …/dry-run?after=&limit=` (`SyncLines.PageAsync`): `after` is a byte offset (the page's `next`), so a page
  costs the same at any depth; a line still being written is left for the next page; `ended` / `summary` null while
  it runs.

## The page

- Administration › Background tasks › **Sync jobs** (`admin?section=tasks&page=sync`, right `sync.manage`): each job
  with its folders (place name › path), mode, last run and summary, or its run (`runText`, **Stop**). The list is
  read every 2 s only while a job runs (`visibleInterval`); a dry run that ends while shown opens its list.
- **Run and delete** (`allowDeletes=true`, asked first) shows when a mirror's last summary says "Nothing was
  deleted" (`deletesHeld`): the summary is the only trace of held deletes the job keeps.
- The editor picks each folder with the transfers' `FolderBrowser`: the source offers every usable connection, the
  target those written to. A job changed keeps its saved folders until that side's picker is opened: the browser
  falls back to the root when a folder can't be listed, which would otherwise be saved as the job's folder.
- The tick **Replace and delete for good** shows for any target connection (the client doesn't know which have a
  trash); the server's `forGoodAllowed` error says when it is needed. Errors show under their fields
  (`name`, `source.path`, `target.path`, `exclusions`, the limits), the picker of a refused folder opened.
- The sync routes answer 409 as refusals (`job-running`, a connection to sign in to again): `Api` calls them through
  `changeOrRefused` (`api-requests.ts`), which rejects instead of resolving with the problem.
- The dry run sheet pages by `next`; a page read with no `next` while the dry run goes on is read again from the same
  offset by **Show more** and replaces itself (no line twice).
- On phones: `tests/e2e/specs/sync.spec.ts` (a job made with both pickers, dry run and its list, run, schedule,
  delete; a mirror's held deletes and **Run and delete**). A new job opens with the source picker open (its button
  says Done): the spec reads `aria-expanded` before tapping. Jobs are shared by every worker: names carry the scratch
  folder's.

## Gotchas

- Dates differ between places (Dropbox's upload time, servers ignoring set dates): never compare a source date with
  a target date; compare each side with what the record says of that side.
- A first run over a target already full of the same files writes nothing (adopted by size, and hash when both give
  the same kind); a different file of the same name without a record is replaced (the old one to the trash).
- Query records bound with `[AsParameters]` name their parameters with `[FromQuery(Name = "dryRun")]`: the property
  names would show in PascalCase in the OpenAPI document.
- The connection index lists a connection's folders in the background when a run opens it: a test failing one
  folder's listing (`FakeAccount.FailNext("list Src/Sub", …)`, paths relative to the connection's root) makes it fail
  every time, or the index takes the failure first.
- Nested `[AsParameters]` records don't bind: `SyncRouteServices` is flat and builds `SyncServices` with the transfer
  records; no property name may repeat across the route's `[AsParameters]` records.

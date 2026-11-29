# Sync jobs

Code: `src/Sfe.Core/Sync/` (`SyncJobStore`, `SyncJobChecks`, `SyncRunner`, `SyncRun`, `SyncDecision`, `SyncRecords`,
`SyncProgress`, `SyncSummary`), entities `Data/Entities/Sync/` (`SyncJob`, `SyncRecord`), `Data/SyncModel.cs`; Api
`SyncJobEndpoints`, `SyncJobContracts` (`SyncJobView`), `SyncRouteServices`, `SyncServices`; shared with transfers:
`TransferOpening` (sides, `HasTrash`), `TransferFilePlacer`, `TransferSignIns`. Tests: `SyncJobStoreTests`,
`SyncJobRouteTests`. Why on transfers and not rclone: [sync-research](sync-research.md). Built in steps 7.2a1–a3 and
7.2b of the [release 2.0 plan](../development/release-2.0-plan.md) (mirror, guards, dry run, page, schedules: later).

## Model

- `SyncJobs` (library database): name, source and target (`*ConnectionId` null = the library, `*Path` relative to the
  place's root), `Mode` (`Copy`; `Mirror` refused until 7.2a2), `ForGoodAllowed`, `OwnerId`, `LastRun`,
  `LastSummary`. At most 100 per space. Words checked in `SyncJobChecks`: paths normalised by the place's rules, the
  two folders not one inside the other in the same place (case ignored, the root holds all).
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
- A subfolder of the source with a file of its name at the target is a conflict; any other failure of a file or
  folder is counted and the walk goes on. The job's own folders missing, or an ended sign-in (the connections
  marked), stop the run.
- Each run is one task-history run (`BackgroundTaskKind.Sync`, `Path` = the job's name; history only, neither listed
  nor schedulable yet; `Cancel` of the kind does nothing). Its summary (`SyncSummary`) is also kept as the job's
  `LastSummary`. The run's progress is its own (`SyncProgress`), not a file job of the board: a run may touch millions
  of files, and the board keeps every item's result. A `JobRun` of no board still counts its bytes and carries the
  access for the writer.

## Gotchas

- Dates differ between places (Dropbox's upload time, servers ignoring set dates): never compare a source date with
  a target date; compare each side with what the record says of that side.
- A first run over a target already full of the same files writes nothing (adopted by size, and hash when both give
  the same kind); a different file of the same name without a record is replaced (the old one to the trash).
- Nested `[AsParameters]` records don't bind: `SyncRouteServices` is flat and builds `SyncServices` with the transfer
  records; no property name may repeat across the route's `[AsParameters]` records.

# Activity (A6)

Code: Core `Activity/` (`ActivityRecorder`, `ActivityGroups`, `ActivityWriter`, `ActivityStore`, `ActivityNames`,
`ActivityCursor`, `ActivityQuery`, `ActivityNews`, `ActivityItem`), entities `Data/Entities/Activity/`
(`ActivityEntry`, `ActivityKind`, `ActivityActor`), `Data/ActivityModel.cs`, `SfeDbContext.Activity.cs`, options
`ActivityOptions` (`files.activity.*`), scans `ScanProgress.NewFolders` / `NewFiles.Folders` / `NewFolderFiles`; Api
`ActivityWorker` (per library, `TenantHost`), `Endpoints/Activity/` (`ActivityEndpoints`, `ActivityViews` the rights
filter, `ActivityContracts`), `TagChangeServices`; client `src/app/activity/` (`ActivityPageComponent`,
`ActivityLineComponent`, `activity-texts.ts`), `dashboard/widgets/recently-added-widget.component.ts`,
`core/models/activity.models.ts`, `styles/activity.css` and `activity-line.css` (lazy, `styleUrl`). Tests:
`tests/Sfe.Tests/Activity/` (`ActivityGroupsTests`, `ActivityRouteTests`, `ActivityStoreTests`), `activity.spec.ts`,
e2e `specs/activity.spec.ts`. User docs: `docs/user-guide/activity.md` (scene `activity`: `activity.png`,
`phone-activity.png`), `browsing.md#dashboard`, `administration/file-management.md#settings`. Epic step A6
(2026-12), built from behaviour only.

## Data (each space's index database)

- `ActivityEntries`: `Id` (long), `Kind`, `Folder` (full path, the index's path collation), `FromFolder` (moves and
  copies), `Actor` (`None` = a scan, `Account`, `Visitor` = no account: visitors, share guests), `ActorId` (accounts'
  id, no FK; the name is read at each answer), `Count`, `Folders` (a line is files or folders, never both), `Names`
  (JSON, the first 5), `Detail` (the tag; the old name of a single rename), `At` (UTC, whole ms: the line's last
  event). Indexes `(At, Id)`, `(Folder, At)`, `(Kind, At)`. Migration `Activity` (SQL Server, PostgreSQL); SQLite
  adds the table at start (`ActivityStoreTests.AnUpdatedInstallGetsTheTableAndTheRight`).
- Full paths, as `Files.FullName`: the folder filter is `SearchPredicateBuilder.InTree`, and moves rewrite the
  prefix the same way. Relative paths are made at answer time (`LibraryPaths.ToRelative`).

## Writing (never on the operation's path)

- `ActivityRecorder` only queues (bounded channel of 10,000, `DropWrite`, one warning): `Items(kind, actor, items)`
  groups the items of one call by (folder, source folder, file/folder) itself, so a job of 100,000 items queues a
  line per folder (`TakingAnOperationOfManyItems…`: < 2 s for 100,000). Off (`files.activity.enabled`) it takes
  nothing.
- `ActivityWriter` (the library's `ActivityWorker`, or tests through `WriteAsync`): waits for news, 1 s more, then
  groups (`ActivityGroups`) and writes in one round: new lines inserted, grown ones `ExecuteUpdate` of count, names
  and time only (a folder moved meanwhile keeps its new path); a grown line pruned meanwhile is inserted again. A
  failed write closes every open group.
- **Grouping**: same kind, actor (account id, or visitor, or scan), folder, source folder, tag (renames group
  whatever their old names), files/folders, within **10 minutes** of the line's last event. Open groups are kept in
  memory (1,000 at most, oldest closed first); a restart starts new lines.
- **Who writes**: `FileOperations` (new file and folder: Added), `UploadArrivals.Landed` (uploads, share drops),
  `StreamedPlacing` (a new file over WebDAV), `FileDeletes` (Deleted, trash or for good; WebDAV DELETE too),
  `TrashChanges.Restored` (from `TrashRestorer`), `PathMoves.Renamed` → `LibraryPathMoves` (from `FileRenames`),
  `JobEndings.Record` (moves, copies; extractions and zips as Added: one call per job), `TagEndpoints`
  (`file-tags` POST: one line per tag added and folder, hidden tags left out, counting the files the change named),
  `ActivityWorker` on `ScanCoordinator.FilesFound` (`NewFiles.Folders`: the 200 folders with the most new files;
  empty for `TaskTrigger.Automatic` scans, which SFE starts after its own copies and restores).
- **Not recorded** (decided 2026-12-07): descriptions, ratings, favourites, collections (personal or shared on their
  own terms, and frequent), scope tagging (whole folders, searches), tags removed, content saved over a file
  (editors, WebDAV PUT over a file), duplicate removal, transfers with connections, trash purges.
- Folder lines follow SFE's renames and moves (`ActivityStore.FollowAsync`, a step of `PathMoves`), so links open the
  new place and the new place's rules decide who sees them. Moves outside SFE are not followed.

## Pruning

- `ActivityWorker` prunes at start and every hour: older than `files.activity.retentionDays` (default 90, 0 = by
  count only), then beyond the newest **50,000** (`ActivityStore.MaxEntries`, not a setting).

## Reading and rights

- Right **`activity.view`** (since **26**, area Library, Members, Read, AtFolder Read, not guests: lines name the
  space's accounts). Revision 25 was the latest when written; parallel branches may take 26 too: renumber on merge.
- `GET api/v1/activity?path=&kinds=&before=&limit=` → `{ items, next }`. Keyset on `(At, Id)` desc, rounds of
  `2 × limit` (≤ 200), at most **1,000 lines read** per request (`MaxRead`): a page may be short with a `next`.
  `path` must be visible (404 otherwise, and for `..`).
- `ActivityViews` (per request, one look per folder): a line shows when the reader `Sees` its folder (rules and where
  links really lead); `Tagged` needs `tags.view` there; `from` only when seen; for folder lines in a folder whose
  rules hide children, names hidden by the policy are dropped and the count becomes the names shown (the others
  can't be told apart), none → no line; a rename's old folder name hidden likewise.
- `mine` (the reader did it) and `name` (account names read once per page with `ShownNamesAsync`).

## Client

- `activity` route (lazy, `?path=`, `?kinds=`), the ⋮ menu's **Activity** (the folder listed; the whole space from
  a search, a collection or a connection), **Show the whole space**, a **Show** select (kind groups), **Show more**.
- `lineText`: one ICU message per kind (`=1` names the item, "the folder X" for one folder; `#` files/folders), the
  subject apart (`You`, the name, `Someone`, `Someone without an account`; a scan: "A scan found …"). Kept whole for
  translators.
- `ActivityLineComponent`: icon by kind, sentence, time, folder link; one item linked beside the folder (a file
  opens in its folder's viewer through `ListingStore.reveal`), several in a list under it (not in the card). Deleted
  items are text only.
- Dashboard card `recentlyAdded` (`kinds=added,copied`, 6 lines, **Show all**), in `DEFAULT_LAYOUT`'s first column.
- First download +0.2 kB (route entry, API method, right id); the page, the line and the card are lazy chunks.

## Gotchas

- `ActivityKind` clashes with `System.Diagnostics.ActivityKind` in a file that imports `System.Diagnostics`
  (tests: alias `Stopwatch`).
- e2e: don't upload through the API in a spec: every worker is the same account, and an upload under way shows on the
  other workers' dashboards and operations panels (`UploadQueue.resume`); the spec makes a file with `files/new-file`.
- The writer writes a second after the operation: tests call `ActivityWriter.WriteAsync` (route tests) or read the
  page again until the line is there (e2e).

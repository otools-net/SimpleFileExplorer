# Recent files

Code: `src/Sfe.Core/Access/PersonalPlaces/RecentFileService.cs` (`RecentFileEntry`), entity
`Data/Entities/Access/RecentFile.cs` (access database, migration `RecentFiles`), routes `api/me/recent-files` in
`src/Sfe.Api/Endpoints/MyAccount/RecentFileEndpoints.cs`; client `ListingStore.reportView` (records), the dashboard card
`dashboard/widgets/recent-files-widget.component.ts`. User docs: `docs/user-guide/browsing.md#dashboard`.

- Per account and space (`UserId`, `TenantId`), in the accounts' database like quick links and home folders: rows
  cascade with the account and the space. Newest first by `OpenedAt`; a file opened again moves to the top (one row
  per path, compared as the host does: `LibraryPaths.PathComparer`, so no unique index); `MaxFiles` = 50, the oldest
  deleted on each record.
- Records of one account run at once (two devices, the client's parallel requests): `RecordAsync` reads untracked and
  writes by `ExecuteUpdate`/`ExecuteDelete` by id (0 rows is fine) plus an insert, never tracked updates or deletes
  (they threw `DbUpdateConcurrencyException`, a 500, when another record had deleted the row). Two records of one
  new path can leave two rows: listings show the newer (`DistinctBy`), the next record deletes the other. Tested on
  SQLite/PostgreSQL (`RecentFileTests`) and SQL Server (`RecentFileSqlServerTests`, `SFE_TEST_SQLSERVER`).
- Recorded by the client: `ListingStore.reportView` (the viewer, an item clicked, Open in new tab) posts the path
  for a library file (not a folder, not a connection) when the session has `account.recentFiles`; failures are
  silent. The route checks `files.view` at the file and that it is a file (404 otherwise).
- Right `account.recentFiles` (`since: 16`, Members, never guests). `DELETE` forgets the account's list in the space.
- Listing: name, kind and extension from the path, `exists` false for a file gone, or hidden by folder rules (as
  quick links). Renames and moves in SFE: `PathMoves` calls `MovePathsAsync` (files and folders). Deletes keep the
  row (shown faded) until newer files push it out.
- The card shows 10 (`RECENT_FILES_SHOWN`) with `formatRelative`; a plain click calls `ListingStore.reveal(path,
  null, true)`: `fromAnotherPage` lists the folder again even when the store's last route was that folder (the
  listing isn't shown, its state is stale), then the file opens in the viewer or is highlighted.

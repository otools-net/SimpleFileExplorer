# Favourites (per account) and ratings (per file, shared)

Code: server `src/Sfe.Core/Marking/` (`FavouriteService`, `FavouriteRows`, `RatingService`, `MarkTargets`,
`FileMarkModels`), entity `Data/Entities/Marks/FileMark.cs` and `FileEntry.Rating`, `Data/FileMarkModel.cs`, search
`Search/MarkFilter.cs`, `Search/SearchMarkTerms.cs`, `SearchPages` (Rating sort); routes
`Api/Endpoints/MyAccount/FavouriteEndpoints.cs`, `Endpoints/FileRating/RatingEndpoints.cs`, `MyAccount/MarkRoutes.cs`,
`Endpoints/Browsing/ListingFavourites.cs`, `Security/RightChecks/FavouriteAccounts.cs`; durability in
`MissingFileRecorder`, `RelinkService`, `TrashIndex`, `DuplicateRemover`; client `src/app/library/marks/`
(`FileMarks`, `FavouriteButtonComponent`, `ViewerMarksComponent`, `MarkCommands`, `FavouritesLinkComponent`),
`search-explain/search-marks.ts`, dashboard `widgets/favourites-widget.component.ts`, `styles/marks.css`. Tests:
`FavouriteTests`, `RatingTests`, `RatingDurabilityTests`, `SearchCombinationTests.Marks` (+ the sort test in
`.Terms`), `SearchSqlTests`, `file-marks.spec.ts`, `favourites-link.spec.ts`, `favourites-widget.spec.ts`,
`search-explain.spec.ts`, e2e `favourites.spec.ts`. User docs: `docs/user-guide/browsing.md#favourites-and-ratings`,
`viewer.md#favourites-and-ratings`, `docs/reference/search-syntax.md#favourites-and-ratings`, `search.md` (sort).
Epic steps QW3 and QW3.5 (2026-12), built from behaviour only.

Decided 2026-12-05 (owner, option D): **the heart is personal, the rating is one value per file for the space**.
The built-in shared tag **Favorite** is another thing (QW3.6 renames the heart "My favourites").

## Data

- Favourites: table `FileMarks` in **each space's index database**: `FileId` (FK to `Files`, cascade), `UserId` (an
  id of the accounts' database: no FK), `UpdatedAt` (UTC, when added). Key (FileId, UserId); index `UserId`. **A row
  is a favourite**: there is no `Favourite` column (dropped in QW3.5), taking a file out deletes the row.
- Rating: `Files.Rating` (`int?`, 1–5, null = none), index `IX_Files_Rating` (the sort, and `rating:N` ranges).
  `FileEntry.MaxRating` = 5.
- Migration `FileMarks` (SQL Server and PostgreSQL) creates the table, `Files.Rating` + index, `MissingFiles.Rating`
  and `TrashEntries.Ratings`; `FileHealthFlags` follows it. Both were **made again in place** in QW3.5 (unreleased):
  old files deleted, snapshot taken back from before QW3, `FileMarks` generated with `HealthFlags` ignored in the
  model for a moment, then `FileHealthFlags` generated. SQLite: `DatabaseSchema` adds the table, the nullable
  columns and the index at start (`FavouriteTests.AnUpdatedInstallGetsTheTableTheColumnsAndTheRights` drops them).
- Favourites follow the index row: renames and moves in SFE keep the id (`PathMoves`); a deleted or vanished file
  takes its favourites with it (cascade). Not kept through missing files, the trash or duplicate merges yet (QW3.6).
  Rows of a deleted account stay (account ids are never reused; QW3.6 cleans them).
- **The rating lasts as tags do**:
  - a file a scan no longer finds is recorded as missing when it has tags **or a rating** (`MissingFileRecorder`),
    with `MissingFiles.Rating`; a relink (automatic or by hand) gives it to the target **unless the target has one**;
  - the trash keeps the ratings of the trashed item's files in `TrashEntries.Ratings` (JSON, path inside the item →
    stars; `""` for a trashed file itself), given back on restore to files without a rating meanwhile (indexed at
    once, as tagged ones);
  - a duplicate removal gives the kept copy the removed copy's rating **only when the kept copy has none** (decided
    2026-12-05: a rating someone gave the kept copy is a choice; "the higher" would overwrite it). The removed copy
    keeps its own in the trash entry for a restore.
- Changing either indexes the file first when needed (`MarkTargets` → `DirectoryIndexer.IndexFilesAsync`, as tags).
  `FavouriteService.ApplyAsync` retries on `DbUpdateException` (two requests adding the same file at once); a rating is
  one `ExecuteUpdate`.

## API and rights

- `PUT me/favourites` `{ path, favourite }` → `{ path, favourite }`; `PUT me/favourites/batch` `{ paths, favourite }`
  → each. Right **`account.favourites`** (since 20, Members, Write, AtFolder Read, never guests; renamed from
  `account.marks` while unreleased). `FavouritesAccount()` (on `AccessState`) = the account when it has the right.
- `PUT file-ratings` `{ path, rating }` → `{ path, rating }`; `PUT file-ratings/batch` `{ paths, rating }` → each.
  `rating` 0 takes it away; outside 0–5 or missing: 400. Right **`files.rate`** (since 20, area Tags, Members, Write,
  AtFolder Read, not guests, like `tags.assign`). Reading a rating needs only seeing the file.
- Both: 404 for a folder, a file not there or not allowed (single form); ≤ 1000 files (`MarkTargets.MaxFilesPerChange`),
  one refused path fails the whole batch (400 `paths`); a missing `favourite`/`rating` is a 400.
- Browse and search answers: `rating` on every indexed file for everyone (read with the index data, `ItemIndexData`,
  so single-item answers going through `AttachIndexDataAsync` carry it too); `favourite` (true or null) for the asker
  only (`ListingFavourites.AttachAsync`, one query per page, logged and skipped if the index can't be read).
- **Not for connection files** (no route takes a connection path; `RemoteFile.HasMark`, `IsRated`, `RatedAs` match
  nothing; a connection search sorted by rating keeps the path order: `RemoteIndexSearch`).

## Search terms and sort

- `fav:yes` / `fav:no`, `rating:N`, `rating:<op>N` (`<`, `<=`, `>`, `>=`, `=`), `rating:none` (= `rating:0`), parsed
  by `MarkFilter` as filters of `SearchQuery.AddFilter` (so `-` negates); a malformed one is ignored (never a word).
- `fav:` reads the **asker's** favourites (`SearchAsk.Account`; none for visitors: `fav:yes` finds nothing).
  `rating:` reads `Files.Rating` through `ISearchableFile.IsRated` / `RatedAs` — anyone's search finds the same.
  Comparisons never match unrated files (as unknown durations); `-rating:<3` finds them.
- Scope tagging of a search passes the asker too (`TagScope.Account`, `[JsonIgnore]`).
- **Rating sort** (search only, `SEARCH_SORTS`): two parts like Duration (`SearchPages`): rated files by
  `ISearchableFile.SortRating` then path, then unrated by path, in both directions; cursor `{stars}/{path}`, `/{path}`
  once unrated. `SearchSqlTests` pin its SQL.

## Client

- `FileMarks` (root): `canFavourite` (`account.favourites`), `canRate` (`files.rate`), `showsStars` (can rate, or the
  file has a rating); two overlays of what this tab changed (favourites, ratings; by path, they win); each change
  shows at once and goes back with a toast when the server refuses. Always the batch routes.
- Heart (`button[sfeFavourite]`) on tiles and rows: an empty one only on hover; `@media (hover: none)` shows filled
  ones only (phones add favourites from the menu). Long press still selects (e2e).
- `ItemCommands`: `favourite` (Add to / Remove from favourites) and `rating` (Rating ▸ No rating … 5 stars), each
  hidden (not greyed) without its right. Selection bar **Favourites** button (fixed label: a changing label made a
  ResizeObserver loop).
- Viewer: keys **H** and **0–5** in `ViewerItemKeys` → `FileMarks.runKey` (a key whose change the file can't take
  is let through); heart and stars in the bar (`sfe-viewer-marks`); **read-only stars** (a `role="img"` span, no
  buttons) for those who see a rating but can't rate, nothing for an unrated file then; stars hidden ≤ 480 px.
- Sidebar **Favourites** (`?q=fav:yes`) and dashboard card `favourites` (`account.favourites` and `library.browse`).
- Search explanation (`search-marks.ts`): a note per kind ("Each account has its own favourites." / "A file has one
  rating, which is the same for everyone in this space."); the syntax summary says the same.

## Left for later

- Favourites through missing files, the trash and duplicate merges; account cleanup; "My favourites" texts (QW3.6).
- The missing-files texts of the client still say "tagged files" (a rated-only missing file is counted there).

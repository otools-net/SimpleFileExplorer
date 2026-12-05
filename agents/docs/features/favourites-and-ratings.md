# Favourites and ratings (per account)

Code: server `src/Sfe.Core/Marking/` (`FileMarkService`, `FileMarkRows`), entity `Data/Entities/Marks/FileMark.cs`,
`Data/FileMarkModel.cs`, search `Search/MarkFilter.cs`, `Search/SearchMarkTerms.cs`; routes
`Api/Endpoints/MyAccount/FileMarkEndpoints.cs`, `Endpoints/Browsing/ListingMarks.cs`,
`Security/RightChecks/MarkingAccounts.cs`; client `src/app/library/marks/` (`FileMarks`, `FavouriteButtonComponent`,
`ViewerMarksComponent`, `MarkCommands`, `FavouritesLinkComponent`), `search-explain/search-marks.ts`, dashboard
`widgets/favourites-widget.component.ts`, `styles/marks.css`. Tests: `FileMarkTests`, `SearchCombinationTests.Marks`,
`file-marks.spec.ts`, `favourites-link.spec.ts`, `favourites-widget.spec.ts`, `search-explain.spec.ts`, e2e
`favourites.spec.ts`. User docs: `docs/user-guide/browsing.md#favourites-and-ratings`, `viewer.md#favourites-and-ratings`,
`docs/reference/search-syntax.md#favourites-and-ratings`. Epic step QW3 (2026-12), built from behaviour only.

## Data

- Table `FileMarks` in **each space's index database** (not the accounts' one): `FileId` (FK to `Files`, cascade),
  `UserId` (an id of the accounts' database: no FK, another database), `Favourite`, `Rating` (1–5, null = none),
  `UpdatedAt` (UTC). Key (FileId, UserId); index (UserId, Favourite). Migration `FileMarks` (SQL Server and
  PostgreSQL); SQLite gets the table from `DatabaseSchema` at start.
- A row exists only while it holds something: favourite false and no rating deletes it (`FileMarkRows`).
- Follows the index row: renames and moves in SFE keep the id (`PathMoves`), so the marks follow; a file deleted,
  or dropped by a scan, takes its marks with it (cascade). Not kept with trashed files, nor copied to
  `MissingFiles`, nor merged by duplicate removal (unlike tags): a restored or relinked file has none. Left for later.
- Rows of a deleted account stay (harmless: account ids are never reused). Left for later: a cleanup.
- Marking a file not indexed yet indexes it first (`DirectoryIndexer.IndexFilesAsync`, as tags).
- Two requests of one account marking the same file at once: `FileMarkService.ApplyAsync` retries on
  `DbUpdateException` (up to 3 attempts).

## API and right

- `PUT me/marks` `{ path, favourite?, rating? }` → the file's `{ path, favourite, rating }` (404 for a folder, a
  file not there or not allowed); `PUT me/marks/batch` `{ paths, favourite?, rating? }` (≤ 1000,
  `FileMarkService.MaxFilesPerChange`) → each file's marks; one refused path fails the whole batch (400 `paths`).
  `rating` 0 takes the rating away; an omitted field stays; both omitted, or a rating outside 0–5: 400.
- Right `account.marks` (since 20: Administrators and Users of existing spaces get it once), `Write`, `AtFolder
  Read`, never guests. `MarkingAccount()` (on `AccessState`) = the account when it has the right, else null.
- Browse and search answers carry `favourite` (true or null) and `rating` (1–5 or null) on each file: one batch
  query per page after the index data (`ListingMarks.AttachAsync`, logged and skipped if the index can't be read).
  Other single-item answers (rename, upload, properties) don't carry them: a renamed tile loses its heart until the
  listing reloads.
- **Not for connection files** (no route takes a connection path; `RemoteFile.HasMark` matches nothing).

## Search terms

- `fav:yes` / `fav:no`, `rating:N`, `rating:<op>N` (`<`, `<=`, `>`, `>=`, `=`), `rating:none` (= `rating:0`), parsed
  by `MarkFilter` as filters of `SearchQuery.AddFilter` (so `-` negates: `SearchGroup.ExcludedFilters`); a malformed
  one is ignored (never a word). `SearchGroup.Marks` is an init property, not a constructor parameter.
- They read the **asker's** marks: `SearchAsk.Account` (null for visitors and accounts without the right: then
  `fav:yes` and `rating:4` find nothing, `fav:no` and `rating:none` everything). Comparisons never match unrated
  files (as unknown durations); `-rating:<3` finds them. SQL: `EXISTS` on `FileMarks` by the key, like tags.
- Scope tagging of a search passes the asker too (`TagScope.Account`, `[JsonIgnore]`: never read from a request).
- **No "Rating" sort** (decided 2026-12-05): the value lives in another table, per account; a keyset cursor would
  need a join per row and a new cursor kind, and no index orders Files by it. `rating:5`, `rating:>=4` cover the need.

## Client

- `FileMarks` (root): the items' marks as the server gave them, plus an overlay of what this tab changed (by path,
  wins); changes show at once and go back with a toast when the server refuses. Always sends the batch route.
- Heart (`button[sfeFavourite]`) on tiles (over the picture, left of the tag and ⋮ buttons) and rows: an empty one
  only on hover; `@media (hover: none)` shows filled ones only (phones add favourites from the menu, so a tap meant
  for the item never adds one). Long press still selects (e2e).
- `ItemCommands`: `favourite` (Add to / Remove from favourites; several: all in, or all out when all are) and
  `rating` (submenu Rating ▸ No rating, 1 star … 5 stars, the current one checked), in the organise group after the
  quick link; hidden (not greyed) where nothing can be marked. The viewer's ⋮ gets them from `ItemMenu`.
- Selection bar: **Favourites** button, a fixed label (a label changing width with the state made a "ResizeObserver
  loop" error in the overflow row: [frontend](../development/frontend.md)).
- Viewer: keys **H** (favourite) and **0–5** (rating) in `ViewerItemKeys` → `FileMarks.runKey`, after the player's
  keys (Space K J L F M S R C) and the viewer's (Z W T E P); they work during a slideshow. `F` was not taken: the
  video player's full screen. Heart and stars in the bar: `sfe-viewer-marks`, `@defer (on immediate)`; stars hidden
  ≤ 480 px (Rating ▸ in ⋮ instead), 26×28 targets.
- Sidebar **Favourites** under Home (`@defer`), a link to `?q=fav:yes` at the top; dashboard card `favourites`
  (`account.marks` and `library.browse`) in `DEFAULT_LAYOUT` after `recent`: the first 10 of `fav:yes`, and
  "See all N in the library".
- Search explanation mirrors the parser (`search-marks.ts`), with a note that each account has its own; the search
  syntax summary (`search-help.dialog.ts`) has a section.
- First download: about +8 kB raw (+1.6 kB gzipped) JS and +1.7 kB CSS (the heart, commands, service, explanation).

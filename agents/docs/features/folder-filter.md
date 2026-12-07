# Folder filter (narrowing a folder to the names that contain a text)

Code: server `Core/Library/NameFilter.cs`, `FolderPageAsk.cs`, `LibraryBrowser.Listings.cs` (`CachedListing.Matching`),
`BrowseEndpoints` (`nameFilter`), `IndexListingFilter` (connection index), `RemoteListings`/`RemoteSnapshot`
(connection read from the provider), `ConnectionFileEndpoints`; client `library/folder-filter/` (`FolderFilter`,
`FolderFilterBoxComponent`, lazy), `ListingPages.fetch`/`reread`, `location.component.html` (`.filter-button`),
`LISTING_KEYS.filter` (F), `styles/folder-filter.css`. Tests: `FolderNameFilterRouteTests`,
`RemoteIndexListingsTests.ANameFilter…`, `RemoteListingsTests.ANameFilter…`, `ConnectionFileRouteTests.ANameFilter…`,
`folder-filter.spec.ts`, e2e `folder-filter.spec.ts`; cost: `FolderNameFilterCostTests` (measurement, below). User
docs: `docs/user-guide/browsing.md#filtering-a-folder-by-name` (image `folder-filter.png`, scene `folder-filter`).
Step E13 of the 2026-12 epic (owner's request: like GNOME Files' folder filter).

## Server

- `GET api/browse` and `GET api/connections/{id}/browse` take `nameFilter`: the items whose name, **extension
  included**, contains the text. Taken literally (`%`, `_`, `[`, `*`, `e:` mean nothing); empty = no filter; over
  `NameFilter.MaxLength` (255) → 400. No new right (`library.browse`, as the listing).
- Applied **before paging**: `offset`, `total`, `directoryCount`, `fileCount` are those of the matches; the client's
  next pages send the same text. Every sort, the account's own folder order, and folder rules (`ListingFilter`)
  apply as without it (rules first: a hidden item never matches).
- **Library folders (disk)**: `NameFilter.Matches` = invariant culture `IndexOf` ignoring case, accents (non-spacing
  marks), kana type and width; without culture data (invariant globalization), ordinal ignore-case. The matches are a
  `CachedListing` of their own kept with the folder's sorted listing (`Matching`, the last 4 texts, ordinal keys) so
  later pages cost a page. A filtered **first page reuses the kept listing** when the folder's last write is unchanged
  (unfiltered first pages read the disk): typing doesn't re-enumerate the folder; SFE's changes and the watchers
  `Forget` it anyway.
- **Connection, from the index**: `IndexListingFilter` adds `EF.Functions.Like(Name, %text%)` on the row's name
  (`d.Name`, `f.Name + f.Extension`), with `EscapeLike`; the text is in the key-paging signature (`IndexListingKey`).
  It compares as the search does: case ignored everywhere (PostgreSQL's `ILIKE` rewrite, SQLite ASCII only),
  accents ignored only on **SQL Server** (`COLLATE Latin1_General_100_CI_AI`). PostgreSQL/SQLite would need an
  accent-folded column or `unaccent` (a migration): not done, the user docs say accents may count in a connection.
- **Connection, from the provider** (not indexed): a snapshot per (folder, order, **text**) holding only the matches
  (`RemoteSnapshot.Kept` on each provider page); it reads on until `MaxItems` match or the folder ends, so a rare text
  in a huge unindexed folder reads the whole folder once (the request is cancelled when the user types on). The
  "only leads to" listing (`ListOnlyAsync`) skips names that don't match before asking the provider.
- No migration, no index: the cost is a scan of the folder's names (memory, or the folder's index range), measured
  below.

## Cost on a folder of 100 000 items

Measured 2026-12-07 on this machine (Ryzen AI MAX+ 395, NVMe; `FolderNameFilterCostTests`, Release, medians of 5,
pages of 200; names `clip 000123.mp4` / `photo 000124.jpg`):

| Listing | Filter | First page (with the count) | Next page |
|---|---|---|---|
| Library folder (disk) | none | 367 ms (reads the disk) | 0.0 ms |
| Library folder (disk) | a new text, any number of matches | 7–8 ms (one pass over the kept names) | 0.0 ms |
| Library folder (disk) | a text typed before (kept, last 4) | 0.0 ms | 0.0 ms |
| Connection index, SQLite | none | 9.5 ms | 0.8 ms |
| Connection index, SQLite | `clip` (33 334) / `07` (13 671) | 65 / 73 ms | 0.9 ms |
| Connection index, SQLite | `12345` (1) / no match | 139 / 136 ms | 57 ms (the rest of the range scanned) |
| Connection index, PostgreSQL 18 | none | 35 ms | 9.4 ms |
| Connection index, PostgreSQL 18 | `clip` / `07` | 46 / 47 ms | 7.7 ms |
| Connection index, PostgreSQL 18 | `12345` (1) / no match | 76 / 87 ms | 41–44 ms |
- Syncing the 100 000 rows from `FakeProvider` for the measurement took 11 min (SQLite) and 20 min (PostgreSQL):
  run it in the background ([long-runs](../environment/long-runs.md)); the library part takes 40 s.
- The database's cost is the `LIKE` over the folder's range of the index (`(ConnectionId, DirectoryId, …)`), with a
  row lookup for the name, counts included: proportional to the folder, not the library. No index can serve a
  `%text%`; a trigram index (PostgreSQL `pg_trgm`) is the way if it ever matters, as for the search.
- The provider path costs the provider's reads of the folder (as an unfiltered first page does), then memory.

## Client

- `FolderFilter` (root, eager, tiny): `open`, `applied` (the text the listing is asked with), `whole` (the folder's
  count before filtering, for "N of M items"), `focusRequests`; `textFor(route, timeline)` is called by every
  `ListingPages.fetch` and `reread`: another place (folder, connection, search, collection, timeline) **closes** it, so
  the filter ends when the user goes elsewhere and is never in the address. A sort change keeps it.
- The box (`sfe-folder-filter`, `@defer` in the location component, its CSS in its chunk via `styleUrl` +
  `ViewEncapsulation.None`): typing waits `FILTER_PAUSE_MS` (250 ms) then sets `applied` and calls `store.load()`
  (a new generation: the earlier request is aborted, the selection cleared, items replaced); Esc or × close it and
  list the whole folder again; the focus goes back to the button.
- Opened by the funnel button in the location bar (`.filter-button`, next to the sort, also on phones) or **F**
  (`LISTING_KEYS.filter`, not in searches, collections or the timeline); F while open focuses the box.
- Everything else acts on the filtered items because they are the store's items: selection, Select all, arrow keys,
  the viewer's next/previous, drags, the change feed's `refresh()` (which re-reads with the text).
- Empty result: "No name matches" with the text (`listing.component.html`).
- First download: 970.7 → 973.4 kB raw (the service, the button, the key, the empty state); the box and its CSS
  are a lazy chunk. No `nameFilter` is sent without a text (`|| undefined`: the specs compare whole requests).

## Traps

- `CachedListing` is a record with private caches: a `with` copy would share them (positions, matches); `Matching`
  builds a new one.
- `RemoteListingQuery.Names` is part of the snapshot key and of `Holds`: a filtered read never serves an unfiltered page.

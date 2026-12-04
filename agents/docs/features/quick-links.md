# Quick links

Code: `src/Sfe.Core/Access/PersonalPlaces/QuickLinkService.cs`, entity in `Data/Entities/Access/`, route
`api/me/quick-links` in `src/Sfe.Api/Endpoints/MyAccount/` (`QuickLinkEndpoints`, `SearchLinkEndpoints`); client
`src/app/library/quick-links/` (`QuickLinksService`, `QuickLinksComponent`, `button[sfePin]`, the saved searches'
`search-link*.ts`, `save-search.ts`, `search-counts.ts`), `ListingStore.reveal`, dashboard widget
`saved-searches-widget.component.ts`. Tests: `QuickLinkTests`, `SearchLinkTests`, `quick-links.component.spec.ts`,
`search-links.spec.ts`, `saved-searches-widget.spec.ts`. User docs: `docs/user-guide/browsing.md#quick-links`,
`docs/user-guide/search.md#saving-a-search`.

- `QuickLinks` table in the accounts' database (user, tenant, path, `IsFolder`, `Position`; no unique index, since
  paths compare as the host file system does: `QuickLinkService` keeps one row per path, max 100).
- `api/me/quick-links` (`account.quickLinks`, never guests): GET, POST `{ paths, position }` (adds, or moves those
  already there, before the link now at `position`; null = new ones at the end), DELETE `?path=`; all answer the whole
  list with `exists`/`kind` read from the disk.
- Client: `QuickLinksService` (root), `section[sfeQuickLinks]` first in the sidebar, `button[sfePin]` (location head),
  the viewer's ⋮ menu (id `quickLink`), the item menu's **Add to / Remove from quick links** (`ItemMenu`, id
  `quickLink`, folders and files), the selection bar's **Quick links**.
- Drags: `QuickLinksComponent` listens to `document:dragstart` and takes the nearest `[data-path]` (tiles, rows,
  folders, breadcrumbs; the selection when a selected file is dragged) as `DRAG_ITEMS`; links move with `DRAG_LINK`.
- A file link calls `ListingStore.reveal`: navigates to the parent, `load()` loads pages until the file is there
  (`REVEAL_LIMIT`), then opens media in the viewer or highlights it (`revealed`).
- Phones reorder in the edit mode (↑/↓), not by dragging.

## Saved searches (search links, 2.1)

- A saved search **is a quick link** (one list, one order, the 100-link limit shared), not a table of its own:
  `QuickLinks.Query` (≤ `SearchQuery.MaxLength`), `Name` (≤ `QuickLink.MaxNameLength` = 100), `Sort` (a `SortField`
  name, null = the search's default), `Descending` (null = false), all nullable (migrations `SavedSearches`, SQL
  Server and PostgreSQL; SQLite adds the columns at start). `Path` is the folder searched (`""` the whole library),
  `IsFolder` true.
- **Identity:** links to folders and files stay one per path (dedup in `LoadAsync` only for them); search links are
  known by **id** (several may search one folder, and a folder's own link may sit beside them). `QuickLinkEntry` carries
  `Id` and `Search` (`SavedSearch`); `AddAsync` matches by id, else a path link by path, else adds.
- **Routes:** `POST me/quick-links/search` `{ name, query, path, sort, descending, position }` (the query goes
  through `SearchQuery.Parse`: too long / too many terms throws `SearchTooLargeException` → the same 400 under `q` as
  `GET search`; an empty one 400 under `query`; `path` a visible folder else 404); `PATCH me/quick-links/{id}`
  `{ name }` (search links only: 404 for a folder's link or another account's id); `POST me/quick-links` takes
  `ids` to move any links; `DELETE ?id=`. All `account.quickLinks`, no new right.
- **The list's answer:** every link gets `id`; a search link has `query` and `order` (`ListingOrder` or null), its
  `name` the user's, and `kind` **`directory`** (not a new `ItemKind` word): a client that doesn't know search links
  (an old tab) shows it as a link to the folder searched. Clients tell them apart by `query != null`.
- `MovePathsAsync` moves search links' folders too (a folder renamed in SFE).
- **Client:** `linkKey(link)` names a link in the list (`path`, or `/<id>` for a search: a relative path never starts
  with `/`); `move`/`remove` take keys. `paths()` (pins) skips search links; `searches()` lists them.
  "Save this search" = the pin button `.search-save-button` in the search box (hidden ≤ 760 px: on phones it squeezed the box below 44 px, e2e `search.spec`) and **Save this
  search…** in the search's background menu (`saveSearchEntry`, called by `FolderMenu` without a new inject); both
  open `SearchLinkDialog` (`dialogs.searchLink`, in `ListingDialogsComponent`), the name proposed by `searchName()`
  of `search-explain.ts` ("Files with “cat” in their name"). Only library searches (no `c`, no `all`).
- A search link's menu (`SearchLinkMenu`): Search, Open in new tab, Rename…, **Tag every match…**
  (`ScopeTagsDialog.open({ path, query })`, with `tags.assign` and no connection listed), then move / remove.
- **Counts:** only the dashboard's **Saved searches** card (`searches`, in `DEFAULT_LAYOUT` after `places`) counts,
  through `GET search` (limit 1: its `total`/`totalCapped`, capped at `FileSearchService.CountLimit`), cached a minute
  per folder and query in `SearchCounts`; the sidebar never counts (one request per link). The Home and quick links
  card opens search links too.

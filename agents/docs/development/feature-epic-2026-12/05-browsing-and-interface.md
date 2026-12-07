# 5. Browsing and interface

Research items E1, E2, E7, E5, E6, E4, E10, E11, E12 ([research](../feature-research-2026-12.md)). E3 is a quick
win ([01](01-quick-wins.md)), E8 is with WebDAV ([03](03-protocols-and-sign-in.md)), E9 with ML
([10](10-local-ml-and-languages.md)). Behaviour of desktop file managers and photo apps only
([clean-room](../clean-room.md)). Every step also follows the list in the [README](README.md).

## E1. Folder tree pane — M

- [x] **E1.1 Endpoint.** Child folders only, paged by keyset, with a "has children" flag cheap enough per page (from
  the index, or a disk peek capped per page).
- [x] **E1.2 Pane.** A collapsible tree on the left (desktop), loading on open, virtual scrolling for thousands of
  children, the current folder revealed and highlighted, open state per browser; phones: a sheet from the location
  bar. Keyboard: arrows, Enter.
- [x] **E1.3 Drops.** A tree node is a drop target (`DRAG_ITEMS`, move jobs). Docs, e2e.

Done 2026-12-06 ([folder-tree](../../features/folder-tree.md); `f6e4b326`…`736a7a8a`): `GET browse/folders`
(keyset by name, natural order then ordinal; `hasChildren` from a capped look at the first 64 entries, else the
index, else null); a foldable **Folders** sidebar section (deferred, hand-made virtual rows, open state per space,
last 300); phones get a sheet from a tree button in the location head; `TREE_KEYS` registry; the change feed's new
`own: true` option; library only (not connections). Not built: dragging a folder *from* the tree. +1.2 kB first
download.

## E2. Details panel — M

- [x] **E2.1 Endpoint.** One "file details" answer (properties, tags, marks, versions count, shares, description,
  photo details when B1 is there) to avoid six requests.
- [x] **E2.2 Panel.** Right-hand panel toggled with `I` / `Alt+Enter`, following the selection; width remembered;
  editable tags/rating/description in place; phones keep the properties sheet. Docs, e2e.

Done 2026-12-06 ([details-panel](../../features/details-panel.md); `61335e28`…`0758f65d`): `GET files/details`
(`library.browse`; `versions` with `files.view`, null for folders; `shares` = the caller's own working links of
exactly this path, with `files.share`; `photo` from the index's columns only, the file read afterwards by
`files/properties/photo`); no rate limit, the client waits 150 ms and cancels; not in the C# facade. Panel from
1000 px wide only (phones in landscape keep the sheet); `LISTING_KEYS.properties` became `details`; eager
`sfe-details-frame` at the saved width + `@defer` content (16.6 kB lazy); heart/stars reuse `sfe-viewer-marks`
(`withKeys`), tags `sfe-details-tags`; a folder's contents counted only on **Count**. +3 kB first download (969.3 kB).
To check later: whether the description is editable in place (the report named heart, stars and tags only).

## E7. Installable app (PWA) with share target — M

- [x] **E7.1 Manifest and icons**; install prompts on Android/desktop; iOS "Add to Home Screen" docs.
- [x] **E7.2 Service worker** caching only the app shell (never API answers or library files); updated at version
  changes without breaking the migration page; a test that the worker never caches `/api/`.
- [x] **E7.3 Share target** (Android): the worker receives the POST and hands the files to the upload code, which
  asks the folder. Docs for Android Chrome.

E7 done 2026-12-06 ([pwa](../../features/pwa.md); `616a2bfa`…`f25061a6`): a hand-written `src/sw.ts` (not Angular's
worker: it serves cached pages first, breaking the update page, and can't take the share target's POST); pages
network-first, hashed build files cache-first, `api/`, `dav/`, `openapi/`, `pdfjs/`, `flash/` never cached; a new
page empties the shell cache; every e2e spec blocks service workers except `pwa.spec`; share target → `received`
page (files kept on the device until uploaded; sign-out forgets them); icons from `agents/tools/pwa-icons/`;
static manifest (E10 can serve it with the server's name). +3.2 kB first download. Left: the owner's checks on a
real Android/iPhone (install, share sheet, offline, upgrade, virtual directory).

## E5. Justified grid and tile size slider — S/M

- [x] **E5.1 Size slider** for every grid, kept per browser.
  Done 2026-12-07 ([tile-size](../../features/tile-size.md); `c12a2374`): `sfe.tileSize` 60–200 %, `--tile-scale`
  scales the grid, folder cards and timeline cells; slider in the top bar from 1001 px, in the ⋮ menu below.
- [x] **E5.2 Justified rows** from the indexed width/height ([resolution](../../features/resolution.md)); unknown
  sizes as squares; works with virtual scrolling and infinite pages.
  Done 2026-12-07 ([grid-shapes](../../features/grid-shapes.md); `de6c4737`): justified rows from the indexed
  width/height already existed (no API change); added a **Square tiles** option (`sfe.tileShape`). Unknown shapes keep
  the folder's typical shape (`--ratio-guess`), not squares.

## E6. Rubber-band selection and touch gestures — S

- [x] **E6.1 Rectangle selection** with the mouse, auto-scroll near edges, Ctrl/Shift to add; no clash with drag
  and drop.
  Done 2026-12-07 ([rubber-band-selection](../../features/rubber-band-selection.md); `8becd81f`, `bbeb9cac`):
  mouse only, from the listing's empty space; Shift/Ctrl/⌘ add, Esc restores; auto-scroll within 56 px; not in the
  timeline; lazy chunk `selection-gestures.ts`.
- [x] **E6.2 Touch**: long-press then slide selects a run; e2e on phones.
  Done 2026-12-07 ([touch-selection](../../features/touch-selection.md); `f8c95e90`): starts from a long press
  that changed the selection; sliding back shrinks the run; e2e `holdAndSlide` (Chromium). A real iPhone still to
  check. First download 966.9 kB.

## E4. Two panes side by side — M

- [ ] **E4.1 Refactoring**: `ListingStore` scoped to a pane (own commit, no behaviour change).
- [ ] **E4.2 Second pane**: library ↔ library or ↔ connection; F5/F6 copy/move; desktop only. Docs.

## E10. Branding and accent colour — S

- [x] **E10.1** Server name, logo, accent colour, sign-in background as server settings, images in the work folder;
  CSS custom properties set before first paint; contrast check of the colour. Docs.
  Done 2026-12-07 ([branding](../../features/branding.md); `ea8524dc`, no migration, right `server.settings`):
  `branding.name`/`branding.accent` in `settings.json`; logo and sign-in picture beside it in `branding/` (one server,
  not a space's work folder; in backups), PNG/JPEG/WebP by magic bytes, not re-encoded, SVG refused, bounded; the
  accent through `/branding.css` linked by `index.html`, outside `/api` (the share page may call guests' routes only;
  `/api` is refused before setup), so no flash; colours adjusted to 3:1 per theme, not refused (`AccentShades` in C#
  and TS must agree); name in the top bars, sign-in and tab title (`BrandedTitle`). The PWA manifest keeps "SFE" (a new
  manifest address could change installed apps). First download 949.5 kB.

## E11. Accessibility pass — M

- [ ] **E11.1** axe-core (MPL-2.0, bundled) checks in the Playwright suite for every page (the media-tools plan
  already started an audit: reuse it).
- [ ] **E11.2** Fix what it finds, area by area (one commit each); a rule in [frontend](../frontend.md).

## E12. Statistics page — S/M

- [ ] **E12.1** A nightly task writes the numbers (files by type, by year, by size band, growth, top tags, largest
  folders) to a small table; a page and dashboard widgets with a lazy chart chunk (read the `dataviz` skill).

## E13. Filter the folder by name — S/M

Owner, 2026-12-07: a box that narrows what the open folder shows to the items whose **name** contains the text typed,
like the folder filter of a desktop file manager (GNOME Files on Ubuntu). Names only: no tags, terms or search syntax.
Folders only: never in search results, the timeline, collections or other listings that are not a folder.

- [x] **E13.1 Server.** The folder listing route takes an optional name filter (contains, case- and accent-insensitive
  the way search compares names; wildcards and the search syntax not interpreted), applied before paging so infinite
  pages and `total` count only the matches; works with every sort, the folder rules (`ListingFilter`), connections
  (their index) and the folders that are listed from the disk. Scale: no read of the whole folder per request beyond
  what the database does with its index; measure on a folder of 100 000 items and write the cost in the note.
  OpenAPI baseline and generated client (an added parameter is allowed in v1). No new right (`files.view`).
  Done 2026-12-07 ([folder-filter](../../features/folder-filter.md); `c2616b4c`, no migration, no right):
  `nameFilter` on `GET browse` and `connections/{id}/browse`, literal (no wildcards), before paging, every sort and
  folder rules; library folders keep the matches with the cached listing (7–8 ms for a new text on 100 000 items);
  connection index by `LIKE` in the key-paged queries (9–139 ms SQLite, 35–87 ms PostgreSQL; accents ignored only on
  SQL Server, as search); provider reads keep a snapshot per text. Trap: `CachedListing` is a record holding
  caches, never `with`.
- [x] **E13.2 Client.** A filter box in the folder's toolbar (and on phones), opened by a button and a key that
  does not clash with the existing keys ([selection-and-keys](../../features/selection-and-keys.md)); the listing
  updates as the user types (debounced, the earlier request cancelled); "N of M items" and a clear button; Esc clears
  and closes; an empty result says that no name matches. The filter belongs to the folder: it ends when the user opens
  another folder or a search, and is not in the address. Selection, Select all, keyboard moves, the viewer's
  next/previous, drag and drop and the change feed act on the filtered items only. Grid, list, tile size and
  justified rows unchanged. User docs with a screenshot, e2e on phones and a computer.
  Done 2026-12-07 (`32d2eb98`): a funnel button next to the sort (phones too) and the F key; a lazy box, 250 ms
  pause then `store.load()`; "N of M items"; Esc and × close; "No name matches"; listing another place closes it, not
  in the address. First download 973.4 kB (6.6 kB left under the warning). Left: accent-insensitive matching on a
  connection's index on SQLite/PostgreSQL (needs a folded column: a migration).


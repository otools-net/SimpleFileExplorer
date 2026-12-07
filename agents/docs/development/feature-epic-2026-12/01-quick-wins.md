# 1. Quick wins

Research items B8, D2, A4, F9, D4, E3 ([research](../feature-research-2026-12.md)). Small features with a large
effect on daily use. B4 ("On this day") needs B1's dates and is in [04-photo-metadata](04-photo-metadata.md).
Every step also follows the list in this folder's [README](README.md) ("Every feature step ends with this list").

Order of the batches (two features at a time, never two migrations at once, never two in the same component):
1. QW1 slideshow (client, viewer) + QW2 saved searches (quick links, one migration)
2. QW3 favourites and ratings (one migration, tiles, search) + QW4 QR code (admin overview)
3. QW5 library health (search terms, a page) + QW6 command palette and shortcut sheet (last: it lists every key,
   the new ones included)

## QW1. Slideshow (B8) — S, client only

Seen in PhotoPrism, Immich, Piwigo, Lychee (AGPL/GPL: behaviour only, [clean-room](../clean-room.md)).
Code: `app/library/viewer/` (`viewer-steps.ts` steps and loads further pages, `viewer-keys.ts`, `viewer-menu.ts`),
`app/settings/` (a browse setting), the player's `finished` output.

- [x] **QW1.1 Play the listing as a slideshow.** A "Slideshow" entry in the viewer's menu and the folder menu (and
  a key in the viewer, e.g. `P`; check `viewer-keys.ts` for a free one): starts at the file shown (or the first
  picture of the listing), steps with `ViewerSteps` (which loads further pages, so a search or a folder of thousands
  works with nothing loaded in advance), skips what the viewer can't show. Interval (3/5/10/20 s, remembered per
  browser), pause/resume on Space, ←/→ step and restart the timer, Esc stops. A visible small control bar that hides
  like the video controls. Videos: off by default; on = play them through and go on at `finished`.
  Audio files are skipped.
- [x] **QW1.2 Shuffle, full screen, screen kept awake, cross-fade.** Shuffle = a random next item among the pages
  loaded (no full list on the client: say so in the docs). Full screen through the Fullscreen API; Wake Lock API
  (`navigator.wakeLock`) while playing, released on pause/stop/hidden tab, guarded where missing. A cross-fade
  between pictures (`prefers-reduced-motion`: none). The next picture is preloaded (`progressive-picture.ts`).
- [x] **QW1.3 Docs and tests.** Vitest: the timer (fake timers), pause, stops at the end (or loops: one option),
  video waits for `finished`, wake lock released. e2e on phones (`viewers.spec.ts` or a new `slideshow.spec.ts`):
  start, pause by tap, swipe. `docs/user-guide/viewer.md` "Slideshow" with a screenshot; key in the keys list.
  Feature note `slideshow.md`.

Done 2026-12-04 ([slideshow](../../features/slideshow.md); `5139f2bf`, `376113b6`, refactoring `8b344e1f`): key
**P** (P/Esc stop, the viewer stays); loops back to the first loaded picture at the end; starts at the file shown,
else the next picture; videos turn their loop off and go on at the player's `finished`; shuffle among loaded items,
← back through the last 100; bar at the top (the video's controls are at the bottom), hidden after 2.5 s with
`ControlsVisibility`; full screen on the viewer's `<dialog>` (no button on iPhone); +7 kB raw to the first download,
the component an 11 kB deferred chunk. Left: a look on real phones (wake lock, full screen, cross-fade).

## QW2. Saved searches (D2) — S/M, one migration

Decision (README): a quick link can hold a search. Code: `Core/Access/QuickLinkService.cs`, its entity in
`Data/Entities/Access/`, `api/me/quick-links`, client `app/library/quick-links/`, dashboard widgets
([quick-links](../../features/quick-links.md), [dashboard](../../features/dashboard.md)).

- [x] **QW2.1 Server: a quick link holds a query.** `QuickLinks` gets `Query` (nullable, ≤ 1 000 like
  `SearchQuery.MaxLength`), `Name` (nullable, ≤ 100) and `Sort` (nullable); a link is a path link *or* a search
  link (the path is then the scope folder, `""` for the space). Migration on SQLite, SQL Server and PostgreSQL;
  existing rows untouched. `POST api/me/quick-links/search` `{ name, query, scope, sort }` (refused when the query
  does not parse: the same 400 as search), rename `PATCH`, the 100-link limit shared. The list answers the kind
  `search`. Tests: service, endpoints, migration on each provider, OpenAPI baseline.
- [x] **QW2.2 Client: save, open, list.** "Save this search" button by the search box when a query is shown (asks a
  name, proposes the query's wording from `search-explain`); the sidebar's quick links show search links with a
  search icon; opening one runs the search in its scope with its sort. Rename and delete as other links.
  Rights: `account.quickLinks` (no new right: say so in the note).
- [x] **QW2.3 Live count.** On the dashboard, a "Saved searches" widget lists them with their number of matches,
  fetched per link through the existing count of `search-sort` (capped like it; shown as "1 000+" above the cap),
  cached briefly in the client. Never counted in the sidebar (one request per link would be too many).
- [x] **QW2.4 Scope tagging and docs.** A search link's menu offers "Tag every match" (scope tagging already takes a
  search). Docs: `docs/user-guide/searching.md` (or the search page) section "Saving a search" with a screenshot;
  feature note `quick-links.md` updated (not a new note).

Done 2026-12-05 ([quick-links](../../features/quick-links.md); `4f0c126c`…`0c3157b3`, migration
`SavedSearches`): a search link answers `kind: directory` with a `query` (an old tab sees a folder link), every link
has an `id`; search links are known by id, folder/file links stay one per path; `POST me/quick-links/search`
`{ name, query, path, sort, descending, position }`, `PATCH me/quick-links/{id}` renames, `DELETE ?id=`; only
library searches (not a connection's nor Everywhere); the count is the search's capped count (10,000+); "Tag every
match" on the sidebar's menu only, with `tags.assign`; the save button by the search box above 760 px, phones save
from the search's ⋯ menu. Trap: `measure.mjs` misreads a wrapped `Results<…>` return type followed by `=>` members.

## QW3. Favourites and ratings (A4) — S/M, one migration

Decision (README): per account, own table. Seen in digiKam, Lightroom, Eagle, Stash, Immich, Nextcloud, Finder
(behaviour only). Code: `Core/Tagging/` for the pattern of per-file data attached to listings
(`TagService.AttachIndexDataAsync`, `ItemIndexData`), `Core/Search/`, `app/library/items/`, `viewer-keys.ts`.

- [x] **QW3.1 Data and API.** `FileMarks` (user, file id of the index, `Favourite` bool, `Rating` 0–5 nullable,
  `UpdatedAt`) in each space's database, unique (user, file); rows removed with the file and followed through moves
  like tags ([path-moves](../../features/path-moves.md)). `PUT api/me/marks` `{ path, favourite?, rating? }` and a
  batch form for a selection (capped). New right `account.marks` (Administrators and Users; not guests). Listings
  and searches attach the marks of the page's files in one batch query, like tags. Not for connection files at
  first (say so).
- [x] **QW3.2 Search terms.** `fav:yes` / `-fav:yes`, `rating:4`, `rating:>=4`, `rating:none`, through
  `SearchQuery.AddFilter` (negatable: [search-terms](../../features/search-terms.md)); the account's marks only.
  A sort "Rating" with keyset cursors ([search-sort](../../features/search-sort.md)) if cheap, else left out.
  Client mirror in `search-explain`. Tests: `SearchCombinationTests` negation test extended.
- [x] **QW3.3 Client.** A heart on tiles and list rows (on hover with a mouse, always when set), the item menu's
  "Add to favourites", the selection bar; in the viewer, `F`? (check free keys; Lightroom uses `0`–`5` for ratings)
  and `0`–`5`, stars in the viewer's bar. A "Favourites" entry in the sidebar that runs `fav:yes` across the space,
  and a dashboard widget "Favourites".
- [x] **QW3.4 Docs and e2e.** Docs page section with screenshots (tile heart, viewer stars); e2e on phones (heart
  tap, no conflict with long-press selection); feature note `favourites-and-ratings.md`.

Done 2026-12-05 ([favourites-and-ratings](../../features/favourites-and-ratings.md); migration `FileMarks`, right
`account.marks` since 20): `FileMarks` (FileId, UserId) in each space's index, cascade with `Files`, a row only
while it holds a favourite or a rating (1–5; 0 in the API takes it away); `PUT me/marks` and `me/marks/batch` (≤ 1000,
one refused path fails all); `fav:yes|no`, `rating:N|<op>N|none`, negatable, the asker's marks only (visitors have
none); no Rating sort (per-account join, no index for a cursor); keys **H** (F is full screen) and 0–5, also in a
slideshow; phones show only filled hearts and add from the menu or the selection bar; stars hidden ≤ 480 px (Rating ▸
in ⋮). Left on purpose: marks not kept through trash, missing-file relinks or duplicate merges; rows of deleted
accounts stay; single-item answers (rename, upload) don't carry marks; connection files can't be marked.

### QW3 rework: personal favourites, shared ratings (owner's option D, 2026-12-05)

Why: QW3 put favourites **and ratings** per account in `FileMarks`. Found after: every space already has a built-in,
shared **Favorite** tag (`BuiltInTags.Favorite`, id 2), so "favourite" now meant two things; marks are lost where tags
are kept (a file moved or renamed outside SFE: `MissingFileRecorder` keeps only tagged files; trash restores;
duplicate merges); a per-account rating can't be sorted cheaply nor written into a photo's metadata (D7). The owner
chose: **the heart stays personal** (`FileMarks`, favourites only), **the rating is one value per file**, shared by
the space (a column on `Files`). Nothing of QW3 is released (not pushed), so its migration, right and routes can still
change without a migration path for them.

- [x] **QW3.5 Shared rating on `Files`.** (One migration: not beside another schema step.)
  - Data: `Files.Rating` (`int?`, 1–5) with an index for sorting; `FileMarks` loses `Rating`. **No new migration**
    (owner, 2026-12-05: unpushed commits may be undone): the unreleased `FileMarks` migration is made again so it
    creates the favourites-only table **and** `Files.Rating` with its index (remove and regenerate the unreleased
    `FileMarks` and `FileHealthFlags` migrations in order on both providers, or edit them with their designers and
    the snapshots; `EveryMigrationOfBothContextsAppliesToAnEmptyDatabase` and the PostgreSQL migration tests must
    pass). SQLite adds the nullable column at start (check `DatabaseSchema`). A `FileMark` row exists only while
    `Favourite` is true.
  - Right: a space right for rating (e.g. `files.rate`, Members, Write, like `tags.assign`); `account.marks` stays
    for the personal favourite (rename it `account.favourites` while it is unreleased, if the catalogue allows).
  - API: favourites and ratings apart (e.g. `PUT me/favourites` + batch, and `PUT files/rating` + batch); browse and
    search items keep `favourite` (the asker's) and `rating` (the file's).
  - Search: `rating:` reads `Files.Rating` (anyone who can see the file; no account needed); `fav:` unchanged. Add a
    **Rating** sort with keyset cursors if `search-sort.md`'s pattern allows (now an indexed column).
  - Durability of the rating: copied with the file into `MissingFiles` (relinked back) and kept through the trash
    (restored back) and duplicate merges (the kept copy takes the higher rating when it has none: decide, write down).
  - Client: stars and Rating ▸ read and write the shared value (hidden without the right, read-only stars shown to
    those who can only see); the keys 0–5 unchanged; texts say the rating is the space's, the heart yours.
  - Tests, docs (browsing, viewer, search syntax, rights, upgrading), CHANGELOG lines rewritten (QW3's are not released:
    edit them rather than add "changed" lines), feature note.
  Done 2026-12-05 (`cc0a4eb8`…`dfa1ce59`): `Files.Rating` (1–5, `IX_Files_Rating`); a `FileMarks` row now **is**
  a favourite (`FileId`, `UserId`, `UpdatedAt`; the `Favourite` column dropped); rights `account.favourites` (renamed
  from `account.marks`) and `files.rate` (Members, Write; since 20); routes `PUT me/favourites[/batch]` and
  `PUT file-ratings[/batch]` (≤ 1000); the rating rides with the index data, so single-item answers carry it;
  **Rating** sort for searches (rated by stars then path, then unrated by path; cursor `{stars}/{path}`), the
  search SQL baselines rewritten; durability: `MissingFileRecorder` keeps files with tags **or** a rating
  (`MissingFiles.Rating`), the trash keeps `TrashEntries.Ratings` (JSON path → stars) given back to files without
  one, a duplicate merge or relink gives a rating only to a copy that has none. Migrations made again (snapshots
  taken back from before QW3, `FileMarks` then `FileHealthFlags` regenerated on both providers). Traps:
  `rewrap-comments.mjs src tests` also rewraps `Sfe.Client/Generated` (run `generate.mjs` after); the SQL Server
  search-SQL baseline needs `sqllocaldb start MSSQLLocalDB` first. Left: e2e `favourites.spec.ts:25` on iphone
  sometimes fails with `NG0750` (a deferred chunk not loaded during a reload): check on `edge`.
- [x] **QW3.6 Personal favourites that last, and one meaning of "favourite".** After QW3.5. (Migration: tables for
  kept favourites.)
  - Keep `FileMarks` favourites where tags are kept: a file with favourites but no tags is recorded as missing too
    (`MissingFileRecorder`), with its favourites (e.g. `MissingFileFavourites`: missing file, user) relinked back;
    trashed files keep them (e.g. `TrashFavourites`: entry, path, user) restored back; a duplicate merge gives the
    kept copy the favourites of the removed ones.
  - Rows of a deleted account removed (a cleanup when an account is deleted, or in a scheduled task).
  - Single-item answers (rename, upload, properties) carry `favourite` (the rating already rides with the index data).
  - The missing-files texts say "tagged files": a missing file kept only for its rating or favourites needs wording
    that fits (Administration › Duplicates & moves, `tracking.missing`).
  - The two favourites: the built-in **Favorite** tag stays (installs may use it; it can be renamed by users). The
    heart's texts say **My favourites** / "Add to my favourites", the sidebar entry and dashboard card too; the tag
    docs and the search help say the tag is shared and `fav:` is yours. Glossary line in `ui-texts.md`. No change to
    the tag itself.
  - Tests (missing-file relink, trash restore, duplicate merge keep favourites; account cleanup), docs, feature note.
  - Its tables also go into the unreleased `FileMarks` migration (made again), not a new one, while nothing is pushed.

QW3.6 done 2026-12-06 (`970572b1`…`761fc0f1`): tables `MissingFileFavourites` and `TrashFavourites` (tables, not
JSON, so the account cleanup deletes by `UserId` through an index), both in the unreleased `FileMarks` migration made
again; a duplicate removal gives the kept copy the union of favourites; a deleted account's favourites go through
`AccessChanges.AccountDeleted` → per-space `FavouriteCleanupWorker` (batches of 1000) plus a sweep at each space's
start; single-item answers carry tags, rating and favourite (`ItemIndex`); texts say **My favourites**, and "missing
files" means files with tags, a rating or favourites. Traps: two `[AsParameters]` records sharing a property name
break every route at start; writing the OpenAPI baseline on Windows turns `
` into `

` in raw-string
descriptions (restore and edit by hand). NG0750 (e2e): a `@defer (on immediate)` chunk still loading when a test
navigates; the e2e guard forgives it when the page navigates within a second.

## QW4. QR code to open SFE on a phone (F9) — S

Seen in copyparty (MIT). Code: `app/admin/` overview, `api/system/info` (the addresses SFE answers on),
`ServerModes`.

- [x] **QW4.1 QR code on the administration overview.** A card "Open on your phone" with a QR code of the address
  the administrator is using (or a choice of the server's addresses on the local network, from the server), drawn
  in the browser by a bundled library (MIT, small; check its licence and size, in a lazy chunk) or our own encoder.
  No external URL. Also in My account for any user? Decide in the step (likely the location menu "Open on phone").
  Tests: the address chosen, the card hidden when the address is `localhost` only (a phone can't reach it: say so).
  Docs: administration overview page.
  Done 2026-12-05 ([qr-code](../../features/qr-code.md); `4afe3dd1`, `2460e4d3`): the `qrcode` package (MIT
  1.5.4, already used by the second step) behind `shared/qr/qr-code.ts`, level M, lazy; the card encodes the page's
  own address unless it is loopback, then the server's addresses from `GET api/system/addresses` (`server.settings`;
  wildcard bindings → private IPv4 of the cards that are up, none in a container); no code on a Local server or one
  listening on localhost only, with the reason; "Open on your phone…" in the ⋮ menu for everyone (the page's
  `location.href`, client only). Trap: client specs may not hold `http://` + a dotted IP
  (`WebClientHasNoExternalResources`). Left: scanning a code with a real phone.
- [x] **QW4.2 Announce `sfe.local` on the network (mDNS), opt-in.** After QW4.1, separate. Local mode only, a
  server setting off by default, a responder (library MIT, e.g. Makaretu.Dns, or our own minimal responder), its
  name configurable. Security note: tells the network SFE is there; the exposure check mentions it. Tests with a
  fake socket. Docs: installation page.

QW4.2 done 2026-12-05 ([local-name](../../features/local-name.md); own responder from RFC 6762/6763 in
`src/Sfe.Api/LocalName/`, no library): `Sfe:LocalName:Enabled` (off) and `Sfe:LocalName:Name` (`sfe`), installation
keys, restart needed; announces only in **External** mode (a Local server refuses other devices, so the spec's
"Local mode only" was turned round), outside containers, on the private IPv4 cards SFE listens on; 3 probes, 2
announcements, goodbye on stop; a conflict → warning and silence (no `-2`); DNS-SD `_http._tcp`; the exposure check
names it; the QR code lists `http://<name>.local:<port>` last. The no-external-URL check now lets `.local` hosts
pass. Checked by hand: `Resolve-DnsName` and `ping` of the name answered. Left: a real phone.

## QW5. Library health (D4) — S each

Seen in Czkawka (MIT core), dupeGuru (GPL: behaviour only), WizTree. Code: `Core/Search/`, `Core/Indexing/`
(`DirectoryIndexer`), `Connections/Previews/MediaSniffer.cs`, `Files/FileChanges/FileNames.cs`.

- [x] **QW5.1 Terms that need no new column.** `s:0` already finds empty files (check); add `empty:folder`?
  Only if folders are rows of the index (check `indexing`); `name:temp` = the temporary files list (`*.tmp`,
  `Thumbs.db`, `.DS_Store`, `desktop.ini`, `~$*`) as one term over names; `name:refused` = names other systems
  refuse (rules of `FileNames`) if expressible in SQL, else in the scan (QW5.2). Negatable; explained.
- [x] **QW5.2 Flags set during scans.** A small `HealthFlags` bit column on the index (migration + backfill on the
  next scan, no forced rescan): content does not match the extension (`MediaSniffer` on the bytes already read),
  media that failed to read (ffprobe or image header failed: the scan already knows), refused names. Term
  `health:badext`, `health:broken`, `health:name`. One migration: never in the same batch as another.
- [x] **QW5.3 "Library health" page.** Under the tools (the duplicates' neighbour), a list of ready-made searches
  with their counts (capped, computed on demand when the page opens, not per listing), each opening the search;
  "biggest files" = a search sorted by size. Selection → Trash uses the existing delete. Right: the search right
  (no new one). Docs with a screenshot; feature note `library-health.md`.

Done 2026-12-05 ([library-health](../../features/library-health.md); migration `FileHealthFlags`): one prefix,
`health:temp|badext|broken|name` (not `name:…`, which reads like a name search), negatable; empty files are `s:=0` (no
term), empty folders none (the search lists files; rows don't prove a folder empty); `health:broken` from existing
columns (width or duration 0 = the scan tried and failed), so old rows count at once; `Files.HealthFlags int?` (bit 1
extension mismatch from the bytes the fingerprint reads, bit 2 a name refused by the portable rules; null = not checked
yet, filled at the folder's next scan, reset by a rename); page `/health` (lazy, ⋮ menu after Dashboard, right
`library.browse`, not under Administration so browse-only accounts reach it), counts one capped search at a time, Trash
from the search's listing. Trap: hidden files, `Thumbs.db` and `desktop.ini` are not scanned by default, so
`health:temp` finds `.tmp`, unfinished downloads and office lock files. `SearchSqlTests` pin the `health:` SQL since `622ecf22` (their write command now covers SQL Server too).

## QW6. Command palette and shortcut sheet (E3) — S

Seen in VS Code, Linear, GitHub, Stash, Gmail (behaviour only). Code: `app.ts` (global keys), `admin/admin-search.ts`
(indexing of admin entries), `files/commands/` (`ItemCommands`, the action registry), `menus/`, every
`*-keys.ts`.

- [x] **QW6.1 Shortcut registry and `?` sheet.** One registry of keys per area (listing, viewer, video, audio,
  editor, text) that the key handlers read their bindings from, so the sheet can't drift; `?` (Shift+/) opens a
  dialog listing the current page's keys, grouped; also in the Help menu. Refactoring the handlers to read the
  registry is its own commit (no behaviour change), then the sheet.
- [x] **QW6.2 `Ctrl+K` palette.** One box: folders (quick links, recent folders, then a folder-name lookup through
  the search API limited to folders, debounced), actions from the action registry allowed for the current page and
  selection, admin sections (`admin-search`), and "Search for …" as the last line. Arrow keys, Enter, Esc; a phone
  gets it from the ⋮ menu. Never `Ctrl+K` inside inputs that use it (text editor: check).
- [x] **QW6.3 Docs and tests.** Vitest for the registry (every handler's key in it: a test that fails on a binding
  not registered), palette results and keys; e2e desktop only; docs page "Keyboard" generated or checked against the
  registry; feature note `command-palette.md`.

Done 2026-12-05 ([command-palette](../../features/command-palette.md); refactorings `0460a2f6`, `5644e5db`): one
`*-key-bindings.ts` registry per area (`keys`, `mod`, `alt`, `shift`…; Ctrl/Alt refused unless named), handlers call
`pressed()`; a spec presses every key × 16 modifier mixes, and a source scan forbids `key === '…'` in the others;
`keyboard.md`'s tables are checked against the registries (`SFE_KEYS_DOCS=write`). `?` now opens the sheet (it was
the search syntax: Changed in CHANGELOG; the sheet links to it). Ctrl+K (⌘K only on a Mac) never in a textarea,
contenteditable, `.cm-editor` or an open dialog. Folders found through `*words` path searches (≤ 100, 250 ms): only
folders with indexed files below. Sheet and palette are one lazy chunk fetched 3 s after start; the first download
still grew +8.7 kB raw (+3.5 kB gzip), partly from esbuild splitting shared modules. Left: registries for the
documents' own keys (PDF, EPUB, CSV, JSON, Markdown find), the admin chips, the sidebar's Esc; `viewer-menu.ts` keeps
a private `VIEWER_KEYS` table of labels not derived from the registry; keys typed before the palette's box has the
focus reach the page.

## Fixes found on the way

Bugs seen by the quick-win agents outside their feature: each a fix commit with a test and a `CHANGELOG.md` line.

- [x] **`RecentFileService.RecordAsync` race** (2026-12-04): two records for one account at once throw
  `DbUpdateConcurrencyException` (500 on `api/v1/me/recent-files`); parallel e2e workers hit it, two devices of one
  account could too. Fixed 2026-12-05 (`6d111b9d`): untracked reads, `ExecuteUpdate`/`ExecuteDelete` by id that
  accept 0 rows; race tests on SQLite, SQL Server, PostgreSQL; the slideshow spec's allowance removed. Left:
  `MovePathsAsync` still saves tracked rows (a rename racing a record: rare).
- [x] **e2e at full parallelism**: `api/v1/files/changes` answers 429 (12 feeds per caller) and fails random viewer,
  navigation and video tests; they pass at `--workers=3` and in the quick set. Raise the limit for the e2e server or
  give each worker its own caller. Fixed 2026-12-05 (`ed92a7d0`): `SFE_E2E_CHANGE_FEEDS_PER_CALLER`, read only in
  Development (`ChangeFeedLimit`), set to 200 by the e2e server; production keeps 12. Full suite at 16 workers: 0 × 429.
- [x] **Landscape e2e failures** (found 2026-12-05, fail at 2 workers too, so not load): tap targets under 24 px in
  landscape (`audio.spec.ts:43`, `:94`: the volume slider 96×16; `picture-editor.spec.ts:9`, `:67`, `:87`: tool
  buttons 38×22), and `phone-link.spec.ts:8` timing out on landscape (QR code ⋮ entry).
  Fixed 2026-12-05 (`dcaff7ac`, `0a760bf5`, `25d2c871`): the ⋮ menu has a max height and scrolls (it ended below a
  360 px screen); the volume slider 32 px high on touch; editor tools `flex: none`, two columns and no status bar on
  short touch screens. Area specs on all four phone projects passed, twice.
- [x] **e2e flakes under load**: `menus.spec.ts:219` (listing scrolled 89 px), `video.spec.ts:138` (full screen not
  left), `tags.spec.ts:82`, `trickplay.spec.ts:12` on android-small; each passes alone.
  .NET: `TaskRouteTests.TasksCanBeStartedAndAreRecorded` found the run still `Running` (2026-12-05, full suite
  while two agents ran e2e); passes 3/3 alone: its wait for the task's end is too short under load.
  Fixed 2026-12-05 (`4ff263d5`): a race, the scan's state turns Completed before its history row is written; the test
  waits for the row's `Finished`, scan waits get `SlowWork.Limit(60)`; 20/20 under 64 busy threads.
  e2e fixed 2026-12-06 (`4871a46d`…`77a0c205`): other tests' toasts covered the pressed element (`uncovered()`,
  `quietToasts()`), Playwright's own tap scrolled the page under the landscape strip, scratch folders' 404s after
  teardown forgiven. Left: WebKit (iphone) taps that never become "stable" under load (most of the full runs' 3–6
  failures: `accounts.spec.ts:158`, `admin.spec.ts:130`, `menus.spec.ts:43`/`:101`, `sync.spec.ts:38`);
  `video.spec.ts:103` (`openVideo`'s poll ran out); `harness.spec.ts`'s "no mouse" regex has a literal backspace for
  `` (fixing it flags `picture-editor.spec.ts` 47–51 and 97–101).
- [x] **`postgres-check/tests.sh` uses a fixed container name** and `docker rm -f` on it first: two sessions at once
  kill each other's run. Give it a per-run name (agents used their own containers meanwhile).
  Fixed 2026-12-05 (`d0d33ca9`): `sfe-postgres-tests-<v>-<pid>-<random>` (or `SFE_POSTGRES_CONTAINER`), removed by a
  trap on exit, INT and TERM; a taken name stops the run. Left: `postgres-check/run.sh` still uses a fixed
  `sfe-postgres-check-<v>` and removes it first.
- [x] **`postgres-check/run.sh`** still uses a fixed container name and removes it first (as `tests.sh` did).
- [x] **Initial bundle over its warning** on `edge` before the epic (1.04 MB against 980 kB; about 1.08 MB after QW1–QW6):
  [bundle-size](../bundle-size.md) — find what grew, move it to a lazy chunk.
  Fixed 2026-12-06 (`740f0262`…`8a908776`): 952 kB raw / 242 kB gzip in 33 files (was 1079 / 271 / 39); reader and
  editor styles as lazy bundles (`LazyStyles`), the video player, selection bar, operations panel, search syntax
  dialog and extract dialog deferred; budget left at 980 kB (28 kB of room). Traps: a style partial linked later
  changes the cascade (`css-overlap.mjs`); jsdom never fires a stylesheet's `load` (`testing/setup.ts` does); never
  junction `node_modules` into a worktree where e2e builds. Biggest left: intl-messageformat 43 kB, search
  explanation 23 kB, the ⋮ menu 17 kB + admin sections 11 kB.

- [x] **.NET flake**: `ConnectionWriteRouteTests.ItemsAreDeletedIntoTheProvidersTrash` (line 171) failed in full
  suites under load. Fixed 2026-12-06 (`c46a041e`): the test fake paged by offset, so a background sync whose pages
  straddled the delete skipped `a.txt` and marked the folder complete; it now pages after the last id handed out,
  like real providers' cursors. Deterministic tests added. Seen on the way (not a bug, maybe a look later): a folder
  deleted while a sync lists it stays `Pending`, and each later change read runs an empty listing pass.
- [x] **`AccessTokenSecret.TryParse`** (fixed 2026-12-06, `1eab6312`) may throw on a malformed bearer token (`Base64Url.TryDecodeFromChars` throws
  `FormatException` on a character outside its alphabet): a 500 instead of a 401. Check the alphabet first, as
  `PublicShareToken` does (found 2026-12-06).
- [x] **OpenAPI baseline written on Windows** turned `\n` into `\r\n` in raw-string descriptions (a CRLF working
  copy). Fixed 2026-12-06 with F1.3 (`d3978591`): `OpenApiDocuments.Normalise`, test `TheCommittedBaselineHoldsNoCrLf`.
  After a merge conflict in `v1.json`, write it again (`SFE_OPENAPI_BASELINE=write`) rather than resolving by hand.
- [x] **Web unit flake: `key-sheet.spec.ts`** fixed 2026-12-06 (`fe219745`): `SidebarComponent`'s host id
  `sidebar` escapes Angular's teardown (it removes `root*` ids only), and Vitest runs with `isolate: false`, so the
  sidebar and its folder tree stayed for the next spec files; the sidebar spec removes `#sidebar` after each test.
- [x] **e2e: sign out from the main menu** fixed 2026-12-06 (`49be9057`, CHANGELOG Fixed): navigate to `/login`
  first, clear the configuration only once the page changed (a proxy session leaves for its sign-out address, merged
  by hand with F2.2). Users saw a console error only.
- [x] **e2e: `accounts.spec.ts:96` and `:158`** fixed 2026-12-06 (`94de482a`): accounts shared between devices raced
  (TOTP time steps, "sign out everywhere"); each test now makes its own account per device and run.
- [x] **e2e flakes `listing.spec.ts:21` and `video.spec.ts:103`** fixed 2026-12-06: the scan panel moved the listing
  for one frame (`a428519c`, app fix `scan/scan-panel-place.ts`, CHANGELOG); `openVideo` quiets other tests' scans
  (`a0739365`). Not fixed: a shrinking scan panel still moves the listing up.
- [x] **e2e runs of two worktrees share port 5181 and `%TEMP%/sfe-e2e`** (and `SFE_E2E_SKIP_BUILD=1` reuses the
  other's build): give each worktree its own port and work folder in `run.mjs`/the e2e server. Agents set
  `SFE_E2E_PORT` and `SFE_E2E_WORK` meanwhile. Also machine-wide: `sfe:proxy-check` and the compose project
  `sfe-security-check`.
  Fixed 2026-12-07 (`dc7f5bd5`): each worktree gets its own e2e port (5300–5899) and `<tmp>/sfe-e2e-<folder>-<hash>` from
  `tests/e2e/scripts/instance.mjs`; the main checkout keeps 5181 and `<tmp>/sfe-e2e`; the variables still win. Still
  shared machine-wide: `sfe:proxy-check` and the compose project `sfe-security-check`.
- [x] **Web unit flake: `phone-card.component.spec.ts`** "offers the server's addresses…" got `…:5000/reset` once
  (another spec's page address leaks in).
  Fixed 2026-12-07 (`e4211d65`): `setup.ts` resets the page address to `/` before each test (`account.spec` left
  `/reset`). Also fixed (`7ba108b4`): the `placeFormatsOnly` leak (`share-file-source.spec`, no EPUB).
- [x] **e2e: `viewer-menu.spec.ts` "rename the picture shown"** fails on android under load (2 of 3; 5/5 alone); suspected
  `ViewerFollow` race: the change feed's refresh arriving before the rename answer looks like the file leaving.
  Fixed 2026-12-07 (`f8b0ef07`, CHANGELOG Fixed): a real race. `ListingStore.refresh` waits for this tab's renames and
  deletions (`OwnWrites`, `ListingPages.reread`); a read that a write started during is read again.
- [x] **e2e: a new member of the Administrators group had no upload button** (found 2026-12-07 by F5; the quotas
  spec uses a server administrator instead). Check whether a space administrator lacks `files.upload` somewhere.
  Checked 2026-12-07: not a bug. Write rights, `files.upload` included, have no default group (`LibraryRights.cs`,
  documented in the user docs); a spec must give the group the right. Owner question in the README.
- [x] **WebKit taps never "stable" under load** (`accounts.spec.ts:156` on iPhone once).
  Fixed 2026-12-07 (`77986e66`): `tapSteady` in `fixtures/touch.ts` (after 5 s of "not stable", its own checks, then
  a forced tap, annotated); used in `accounts.spec.ts` only.
- [x] **Remove from index counts tagged files only** (`taggedFiles`): files with a rating or favourites are kept as
  missing too since QW3.5–3.6; the dialog's count and wording should say so.
  Fixed 2026-12-07 (`d13710c7`, CHANGELOG Fixed): `keptFiles` (tags, rating, favourites, collections, description;
  `MissingFileRecorder.HasWhatFollows`) in the stats and in `GET`/`DELETE api/v1/index/folder`; dialog and docs say it.
- [x] **Screenshot scenes failing**: `tags` (`selection-bar-phone.png`: `.selection-box input` null), `wizards` and `searchBox` (`getBoundingClientRect` of null; `search-help.png` out of date);
  `selection-bar-phone.png` is out of date since QW3.
  Fixed 2026-12-07 (`3e5d627b`): `tags` (`.select-box input`), `searchBox` (`?path=Photos`) and `wizards` (the picker
  starts in the library; path masked); the affected shots regenerated.

- [x] **Administrators get the write rights by default** (owner, 2026-12-07): `files.upload` and the other write
  rights of `LibraryRights.cs` (now `new([], W, Writable)`) go to the built-in Administrators group; existing installs
  get them through a `since:` revision (28: C3 took 27); user docs (`managing-files.md`,
  `file-management.md`) and the e2e specs that give the right by hand updated; CHANGELOG.
  Done 2026-12-07 (`cc857003`): the ten file management rights (`files.createFolders`, `createFiles`, `rename`,
  `move`, `copy`, `compress`, `extract`, `upload`, `delete`, `deletePermanently`) default to Administrators, `since`
  raised to 28 (`LibraryRights.AdministratorsChangeFiles`); existing spaces get them once, a right taken away after
  the update is not given back; read-only spaces and server-disabled rights still win. Side effects: Administrators
  members can write through WebDAV (when on) and make drop links (when shares are on). Raising `since` gives a right
  to every default group again (written in the rights note). Next new right: 29.
- [x] **Line endings**: `* text=auto eol=lf` at the top of `.gitattributes` (the rules below it still win), then
  `git add --renormalize .` and fresh working copies; check that nothing but line endings changes.
  Done 2026-12-07 (`f06d0c61`): the repository was already LF (only `.gitattributes` changed); working copies
  rewritten; only `*.cmd` and the `-text` samples stay CRLF. New worktrees are LF.

- [x] **.NET flake: `QuotaLimitTests.AChunkIsRefusedWhenTheLimitWasLowered`** failed once in a full suite under load
  (E13's run, 2026-12-07), passed alone.
  Fixed 2026-12-07 (`4e4977a3`, CHANGELOG Fixed): a real race. A ledger reload whose database read came before a
  count was stored lost that count (`QuotaLedger.Load`), so a lowered limit let a chunk through; counts are numbered
  and `Load` keeps the newer ones; `QuotaLedgerTests`.
- [x] **First download near its warning**: 973.4 kB of 980 kB after E13 (2026-12-07). Find what grew in the epic and
  defer it before the next client-heavy step ([bundle-size](../bundle-size.md)).
  Fixed 2026-12-07 (`9dc50b73`): 973.9 → 946.0 kB raw (243.6 kB gzip); @use-gesture by `import()` (~25 kB), search
  everywhere deferred (~9 kB). Candidates left in the note: the video player's CSS, the notification panel, the icon
  sprite.

- [x] **e2e `harness.spec.ts:97`** ("no mouse in the specs, unless a line says why") fails on `pre-release`: 81
  mouse calls without a `// mouse:` comment in specs from the epic (`collections.spec.ts`, `descriptions.spec.ts`…).
  Add the comments or use taps (found 2026-12-07).
  Fixed 2026-12-07 (`6e709f70`): `press()` in `fixtures/touch.ts` (a settled tap on touch, a click on desktop),
  `// mouse:` on desktop-only lines, swipes for finger drags on Chromium, `quietToasts` in specs that tap; heic-raw
  allows the SVG thumbnail 404.

- [x] **.NET flake: `MigrationTests.TheUpdatePageMakesABackupWithTheSetupCodeDownloadedOnce`** (line 306): in the
  full suite on the combined `pre-release` (2026-12-07, `3c19ae30`) the backup link answered 200 `text/html` (the
  client's page, so the download route didn't match) instead of the zip; the class passed alone (13/13). Check
  whether the link can expire or be taken by the fallback under load.
  Fixed 2026-12-07 (`e26dff11`, CHANGELOG Fixed): a real bug. The SQLite online backup had no busy handler, so a
  moment's lock gave a 500 (update page and Administration › System); the test then fetched `/` from an empty link.
  `SqliteCopy` sets `busy_timeout` and retries up to 30 s; `BackupWriterTests`.

- [x] **.NET test `VideoSubtitleTests.ATextTrackComesAsWebVttAndIsKeptUntilTheVideoChanges`** fails wherever Ubuntu's
  ffmpeg (6.1 and 8.0) is installed: the cues come 23 ms later (`00:00.523`) because the sample starts at −0.023 s
  (AAC priming); the Windows build gives `.500`. Accept the shift or use a sample without priming (found by H1).
  Fixed 2026-12-07 (`deafa5f6`, test only): Ubuntu's ffmpeg counts cues from the file's start (−0.023 s), as SFE's
  conversion streams do (no `-copyts`), so the cues stay in step with them; no shift in SFE; the test accepts
  0.500–0.549; passes on Ubuntu 26.04 (image-ffmpeg-tests).

- [x] **e2e: `similar-pictures.spec.ts` floods every admin page with toasts** ("search for similar pictures is done")
  when it runs beside other specs (5 devices at once), covering taps and breaking `picture-editor.spec.ts`. Give it its
  own account or stop the broadcast before the next full e2e run (found 2026-12-07).
  Fixed 2026-12-07 (`fb7e076c`): telling only the starting account is by design; the spec signs in as its own
  administrator (`signInAsOwnAdministrator` in `fixtures/accounts.ts`; `quotas.spec` uses it too).
- [x] **e2e iPhone flakes**: `stacks.spec.ts:48` opens the DNG of a pair; `folder-filter.spec.ts:39/42`'s crumb tap
  doesn't always navigate; a tile tap sometimes doesn't open the viewer (models, design, office); `harness.spec.ts:38`
  on iPhone and landscape; WebKit logs "ResizeObserver loop completed…" as a console error now and then.
  Fixed 2026-12-07 (`9f107d88`, test only): WebKit on Windows sometimes gives a tap's click `shiftKey: true`, so
  the app did a Shift+click (new tab, crumb left to the browser): the `tapKeys` fixture corrects it; under load WebKit
  starves animation frames, so `settled` takes a frame or 50 ms and `tapSteady` handles a stability check that never
  ends; the guard ignores the ResizeObserver notice. stacks:48 and harness:38 did not reproduce.

- [ ] **.NET flake: `SearchSuggestionTests.OutOfTimeGivesWhatWasFoundAndAnUnknownFolderNothing`** fails when its class
  runs as a whole (also on an unchanged checkout), passes alone (found by E10, 2026-12-07).
- [x] **e2e `pages.spec.ts:18` [landscape]**: the help page's `a.help-name` tap target is 56×20 (failed twice; not
  confirmed on a build before E10).
  Fixed 2026-12-07 (`ccc80528`, CHANGELOG Fixed): the help bar's **Help** link is at least 24 px high.

- [ ] **e2e load timeouts** in the full run (2026-12-07, 901 passed, 3 failed): `collections.spec.ts:55` on iphone and
  `watched.spec.ts:70` on desktop, both passing alone. Watch them; raise their timeout if they come back.

- [ ] **Add-connection wizard blocks optional fields** (found by F6.1, 2026-12-07): `signInReady` requires every field,
  so FTP's optional `certificate` and its unticked `plain` box keep **Next** disabled. Optional fields must not block.
- [ ] **Connection screenshots out of date**: a fresh `connections` scene changes 6 images (the sidebar changed); retake
  them, and `group-editor.png` (Administrators now have the file rights).
  Deferred (owner, 2026-12-07) to the fine-tuning session after the epic: the interface will change in places.

## Done

(Steps move here as one line each when the feature is finished.)

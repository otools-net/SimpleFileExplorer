# 2. Sharing and working together

Research items A1, A2, A3, A5, A6 ([research](../feature-research-2026-12.md)). Seen in Nextcloud, Seafile
(AGPL/GPL), Immich (AGPL): **clean room**, behaviour only; FileBrowser Quantum and copyparty may be read
([clean-room](../clean-room.md)). Every step also follows the list in the [README](README.md).

A1 opens SFE to people with no account: read [security](../security.md) and the
[security-audit-2026-12](../security-audit-2026-12.md) going-online checklist before A1.1.

## A1. Public share links for files and folders — M/L

- [x] **A1.0 Design note** (no code): `agents/docs/features/public-shares.md` draft: data model, token format and
  length, how rights are checked per request (the owner's *current* rights and folder rules), the anonymous route
  group and its rate limits, what the guest page shows, what follows renames, what the exposure check says, the
  setting that turns shares on (per space, off until an administrator turns them on: owner, 2026-12-04). Owner reads it.
  Done 2026-12-06 ([public-shares](../../features/public-shares.md), threats in
  [public-shares-security](../../features/public-shares-security.md)); the owner answered its questions the same
  day. **The note's §8 replaces A1.1–A1.5 below where they differ**: new tables `PublicShares` + `PublicShareItems`
  (not `ShareLinks`), links `<app>/share#<token>`, `files.share` is a Write right, `shares.manage` new, search shares
  frozen into items, targets by path (followed by `PathMoves`; a share ends when its target goes).
- [x] **A1.1 Data and owner API.** Done 2026-12-06 (`f025d7b6`, `6294163f`, accounts migration `PublicShares`):
  rights `files.share`, `shares.manage` (since 21); settings `shares.*` (right `shares.manage`); routes
  `me/shares`, `access/shares`; `shares-off` (409) refuses making and changing only; the library root and the work
  folder can't be shared; a search share over `MaxItems` is refused; files dropped one by one by a scan end their
  shares at the next guest request (`EndMissingAsync`). Seams for A1.2: `PublicShareToken`, `PassStamp`,
  `PublicShareServices.SharesOn`. (Original text:) Extend `ShareLinks` (target kind file/folder/selection/search, path or index file
  id, expiry, password hash, download limit and count, allow download, show sub-folders, created by, created at) with
  a migration on the three providers; existing external-player links untouched. Owner routes: create, list mine,
  change, revoke. Right `files.share` (Read kind). Links follow renames ([path-moves](../../features/path-moves.md))
  and die with their target.
- [x] **A1.2 Anonymous routes.** Done 2026-12-06 (`a5db23b1`, `d7110417`): `api/v1/shared` (`open` → pass cookie
  `sfe.share.<id>` 12 h, summary, items, raw, thumbnail, zip); one fixed 404 `share-gone` for every way a share can't
  be seen; items of an items share named by position; any answer holding byte 0 counts as a download (ranges can't
  bypass the limit); shared routes take a space's services from `SharedScope.Library` (not `TenantMiddleware`);
  `IArchiveAccess.Shown` keeps a share's zip from naming folders above it. Flood limits and the password queue are
  checked by review only. (Original text:) `/s/{token}` group: listing (paged), raw file with ranges, thumbnail, zip of a
  folder through the existing streamed zip; password check with its own rate limit and a short-lived cookie scoped
  to the token; each request re-checks the owner's rights and the link's options. Security headers and sandbox as
  library content. Audit log lines. Tests: every option, revoked/expired/limit reached, owner losing the right,
  path traversal in the token routes.
- [x] **A1.3 Guest page.** Done 2026-12-06 (`47f57085`…`476186a7`): lazy `share` route + style bundle, `SharedApi`
  (only `api/v1/shared/*`; the token only in `open`'s body), `ShareSession` re-opening from the fragment on a 404,
  paged listing, guest viewer (pictures, players, format views through `FILE_SOURCE`), app keys/palette/notices off
  on that page; guest chunk ~34 kB, first download +0.7 kB; screenshot scene `share-page` runs a second app in
  External mode. e2e guests send their own `X-Forwarded-For` so the open limit isn't shared by workers.
- [x] **A1.3b Preview as the design says** — done 2026-12-06 (`1f4ab300`): reading is never counted and works for
  every type whatever `AllowDownload` says (non-inline types still sent as attachments with the sandbox CSP); only
  `download=true` needs the option and counts; guest EPUB route `shared/{id}/epub/{book}/{**entry}` (`book` is the
  guest path in base64url, `-` for a share of one file); failed media loads re-check the pass once (one check at a
  time, none for 10 s after a good one). Not copy protection: a guest can save what they can see. Found (found by A1.3): the guest routes serve every non-inline type (PDF,
  Markdown, CSV, JSON, text other than `.txt`) as a download, so a view-only share can't preview documents and each
  reading counts as a download. Design §4: only `download=true` counts. Serve those types for preview (sandboxed,
  never run as a page) whatever `AllowDownload` says, count only `download=true`, and update the guest page's notes
  and docs. Add a guest EPUB route (`shared/{id}/epub/…` as `api/v1/files/epub/…`) so books open on the guest page;
  archives, Flash and subtitles stay download-only (say so). Image/media 404s after the pass ends re-open too.
  (Original A1.3 text:) A lazy `share` route: stripped listing (no sidebar, no admin), the viewer, download
  buttons by option, a password page. Phone layout and e2e.
- [x] **A1.4 Share dialog and "My shares".** Done 2026-12-06 (`f6f500ce`…`3f6cb489`): "Share…" in the item menu,
  selection bar, folder menu (not the library's top), searches and saved searches; ends 1/7/30 days, the space's
  longest life, Never (only without a maximum) or a date; link with Copy and QR; My account › Share links lists
  "Public links" above the player links; Administration › Spaces & accounts › Public links (`shares.manage`, every
  space for server administrators); `api/v1/config` gained `shares {on, maxDays, requirePassword, maxItems}` (no
  owner route told the dialog the space's rules); hidden while off, in connections and in a search everywhere.
  The e2e specs turn `shares.enabled` on for the shared e2e server. (Original:) "Share…" on a file, folder, selection and search; the options; copy
  link; QR code (reuse QW4). My account › Share links lists them with counts; administrators see every link of a
  space and can revoke.
- [x] **A1.5 Exposure and settings.** A space setting turning shares on/off; the exposure check warns when shares
  are on without https; a line in the next security audit. Docs: user guide "Sharing" and administration pages with
  screenshots.
  Done 2026-12-06 (`87edabf8`…`024dd9ba`): page Administration › Spaces & accounts › **Public link settings**
  (`shareSettings`, right `shares.manage`; not in the Files tab like WebDAV, since the same right sees the links);
  exposure items `shares-on` (notice) and `shares-without-https` (warning), not counted by getting-started's "Ready
  for the internet"; `security-check/shares.sh` (86 checks passed; made-up tokens must be well formed: 8 + 24 random
  bytes); docs and `admin-share-settings.png`; audit note's "For the next audit". Left out: a getting-started item,
  and a "how many links come back" notice when links are turned on again (design §7). **A1 is complete.**

## A2. Upload-only links ("file drop") — S, after A1

- [x] **A2.1 Upload option on folder shares.** "Guests can only send files" (no listing); uploads reuse resumable
  `Uploads` under the share token; clashing names kept as both; a size quota per link and per file; the owner gets
  a notification. Guest page: a drop zone and progress. Tests: quota, clashes, partial-file rules, no listing leak.
  Done 2026-12-06 ([file-drop](../../features/file-drop.md); `6a296547`…`a94f3e59`, accounts migration
  `PublicShareDrops`, six nullable columns): a new kind `PublicShareKind.Drop` (every reading route and
  `SharedScope.Resolve` refuse it by kind), chosen only when the link is made; guests' uploads under
  `api/v1/shared/{id}/uploads` (resumable `Uploads`, `ShareId` on the upload); a total per link (1 GB proposed,
  `shares.maxDropMegabytes` 10 240, 0 = none) counting unfinished uploads at full size under one lock per link;
  optional largest file (the space's upload limit still applies); one plain name per file, Windows rules everywhere,
  8.3 short names refused, a name taken kept as both (204 either way); 20 unfinished uploads and 10 000 files per
  link; the owner's `files.upload` at the folder checked on every request; owners told at most once a minute through
  the change feed, `POST me/shares/received` (one toast per link); no guest name or message (decided); rate limits
  `share-drop`, `share-drop-chunks`; `shares.sh` 114 checks. Traps: nginx answers 400 to a POST without
  Content-Length; guests share the space's 200 unfinished uploads cap; a guest upload swept after 48 h idle shows
  "gone" until the page reloads.

## A3. Collections (albums) — M

- [x] **A3.0 Decide**: own tables (recommended) vs a tag with order and cover. Write it under Decisions.
  Decided 2026-12-07 (coordinator): **own tables** (README, Decisions). A3.3 waits for the accounts database.
- [x] **A3.1 Data and API.** `Collections` (space, owner, name, cover file id, shared with the space or not) and
  `CollectionItems` (collection, file id, position) keyed by the index's file identity so moves keep them
  ([missing-files](../../features/missing-files.md) relinking). Keyset paging; reorder by moving a block. Right
  `collections.edit` (and read through the files' own rights: an item the reader can't see is not shown).
- [x] **A3.2 Client.** "Add to collection…" in item menu and selection bar; a collection page reusing the listing
  and viewer; drag to reorder (phones: Move up/down); set cover; sidebar section. Docs, e2e.
  A3.1–A3.2 done 2026-12-07 ([collections](../../features/collections.md); `e5e49d27`…`4e5e8487`, index migration
  `Collections`: `Collections`, `CollectionItems`, `MissingFileCollectionItems`): positions spaced 2^24 apart (a
  block takes numbers in between; renumbered only when a gap runs out; no collation needed), keyset on (Position,
  FileId); caps 10 000 files, 500 collections per account and space, 1 000 per change; right `collections.edit`
  (since 24, Administrators and Users, not guests); only the owner changes, shared ones read by anyone with
  `library.browse` (403 on changes), private ones 404 to others; items filtered by each reader's folder rules (SQL
  then `Seen`); a cover shown only to readers who see it; missing files kept like favourites and put back when
  relinked; deleted files leave (cascade), the trash keeps no membership; duplicate removal moves places to the kept
  copy; the page is the listing's `?col=` mode (counted as a search: paste and the background menu are off there),
  drag on desktop, Move up/down on phones; no `in:` search term. +6.2 kB first download (948.1 kB).
- [x] **A3.3 Share a collection** as one A1 link (target kind collection).
  Done 2026-12-07 (`896c5948`…`71e41281`, accounts migration `PublicShareCollections`): `PublicShareKind.Collection`
  plus `PublicShares.CollectionId` (`Path` null, so path moves and deletes never touch these rows); only the
  collection's owner shares it (private 404, shared 400 for others); read at each request as the owner sees it then
  (folder rules in SQL, then `files.view` + `files.share` per file; losing `files.share` or being disabled pauses
  it); guests name files by index id (positions shift), file names only, never folders; pages by cursor
  (`items?after=`); the zip leaves out what can't be downloaded (view-only links 403), bounded by the zip limits;
  deleting the collection ends its links (`Deleted`), a request finding it gone or another owner's ends them
  (`Missing`); lists name the collection, read per request. `shares.sh` 137 checks. +0.6 kB first download.

## A5. Descriptions and comments — M

- [x] **A5.1 Descriptions.** `FileNotes` (file id, text ≤ 10 000, author, updated) per space; Markdown through the
  existing safe renderer; shown under the viewer and in properties; search term `desc:word`. Right `files.describe`.
  Done 2026-12-07 ([descriptions](../../features/descriptions.md); `10e24594`…`a3182e2d`, index migration
  `FileNotes`: `FileNotes`, `MissingFileNotes`, `TrashNotes`): one description per file for the space, no history;
  **the trash keeps descriptions** and a restore gives them back (only a delete for good removes them); relinks and
  duplicate removal give one only to a file without; right `files.describe` (since **25**; Administrators and
  Users, not guests; "at folder: Read" like tags and ratings); `GET`/`PUT file-notes` (empty text deletes), `note` in
  properties and details, `described` on listings (one query per page); `desc:word`, `desc:"phrase"`,
  `desc:yes|no`, negatable (bounded LIKE; full text is D3); links open in a new tab with `noopener`, remote pictures
  never load; edited in place in the details panel and properties, a folding strip under the viewer
  (`sfe.viewer.note`), no viewer-menu entry (`viewer.component.ts` at 400 lines). +0.8 kB first download (948.9 kB).
  Seen: `viewer-menu.spec.ts` rename on android fails under load (suspected `ViewerFollow` race; in the note).
- [ ] ~~**A5.2 Comments**~~ not built (owner, 2026-12-05). A thread per file with author and date; notifications to
  the people in the thread.
- [ ] **A5.3 Text with the files** (after D7): read/write XMP `dc:description` or `descript.ion`, opt-in.

## A6. Activity feed — M

- [x] **A6.1 Data.** `Activity` table per space (kind, path, actor, time, count for grouped events), written by file
  jobs, uploads, tags and trash; capped and pruned by a scheduled task; reading filtered by the reader's folder
  rights at read time (keyset pages, a cap per page).
- [x] **A6.2 Page and widget.** "Activity" page per folder and space, a dashboard widget "Recently added", grouped
  ("Ana added 120 files to Photos/2026"). Kept apart from the admin log. Docs.

A6 done 2026-12-07 ([activity](../../features/activity.md); `59f7b4c2`…`2bff60e1`, index migration `Activity`:
`ActivityEntries`): recorded: added (uploads, drops, new files and folders, network drive, extractions, zips),
moved, copied, renamed, deleted, restored, tagged, scans (one line per folder, the 200 with most new files; not the
scans SFE starts itself). Not recorded: descriptions, ratings, favourites, collections, tags removed, folder-wide
tagging, overwrites, duplicate removal, connection transfers, purges. Grouped in memory over 10 minutes (kind,
person, folder, source folder, tag; a restart starts new lines); writes queued and saved once a second by
`ActivityWorker`; kept 90 days (`files.activity.retentionDays`, 0 = by count) and 50 000 lines per space, pruned
hourly; `files.activity.enabled` (on); lines follow folder moves; `GET activity` filtered by folder rules when read
(source folder and folder names only if visible, counts reduced to what is seen; tags need `tags.view`), keyset on
(time, id) with a path-prefix filter, ≤ 1 000 lines read per request; right `activity.view` (since 26, not guests);
lazy page (`?path=`, `?kinds=`) from the ⋮ menu; card `recentlyAdded` in the default layout. +0.2 kB first download.

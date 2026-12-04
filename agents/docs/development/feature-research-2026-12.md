# Feature research (2026-12): similar apps, and what SFE could take from them

Research note, not a plan: what comparable self-hosted apps offer that SFE does not, and what adding each would mean
for SFE. Nothing here is decided. The work is planned in steps in the [feature epic](feature-epic-2026-12/README.md);
the licences of the projects read, and the clean-room rule, are in [clean-room](clean-room.md).
Code: none yet. It touches `Core/Indexing/`, `Core/Search/`, `Core/Access/`, `app/library/` and others, as each item says.

## How this was made

- **Repositories read** (shallow clones, outside the repo, in `C:\Users\Fenix\AppData\Local\Temp\sfe-research\` on the
  2026-12-04 machine; a temp folder, can be deleted): `copyparty` (9001), `filebrowser` (FileBrowser Quantum,
  gtsteffaniak), `immich`, `photoprism`, `stash`, `czkawka`, `tagspaces`, `spacedrive`.
- **Known from their docs and web searches:** Nextcloud (+ Memories app), Seafile, Filestash, FileRun, Cloudreve,
  Jellyfin / Plex / Emby, Navidrome, Komga / Kavita, Calibre-web, LibrePhotos, Lychee, Piwigo, digiKam, Eagle,
  Hydrus Network, TagStudio, Everything (voidtools), WizTree / WinDirStat, dupeGuru, Total / Double Commander.
- **Context:** the original File Browser (`filebrowser/filebrowser`) was archived around 2026-09-01, with no more
  fixes. Its users are moving to FileBrowser Quantum, copyparty and others, so a maintained, safe file explorer has
  an opening right now. Immich (v3.4, 2026-11) is the reference for photos: OCR, CLIP smart search, faces,
  workflows, non-destructive edits.
- **SFE checked first** (feature index, `docs/`, code), so nothing below is something SFE already has. Already
  there and **not** listed: share links for external players, one-time zip links, TOTP second step, access tokens +
  OpenAPI, hierarchical coloured tags (TagStudio model), duplicates, similar videos, trash, versions, undo, sync jobs,
  six cloud/server connections, archive browsing, EPUB/PDF/Flash/CSV/JSON/Markdown viewers, text editor, picture
  editor, trickplay, ffmpeg streaming, dashboard widgets, quick links, home folder, notifications, change feed,
  scheduled tasks, backups, exposure check, i18n texts marked (English only).

## Where SFE stands

| App | What it is | Where SFE is ahead | Where it is ahead of SFE |
|---|---|---|---|
| FileBrowser Quantum | Go web file manager | Index, tags, duplicates, viewers, connections, undo, trash | OIDC/LDAP/proxy sign-in, public shares with options, quotas, office previews, branding |
| copyparty | Python file server | UI, rights model, viewers, tags | WebDAV/SFTP/FTP/SMB *server*, audio tags + playlists, upload by drop to check for duplicates, event hooks, OPDS/RSS feeds, QR code, zeroconf |
| Nextcloud | Cloud suite | Speed at scale, no import, media handling | Public shares, comments, activity, office editing (Collabora), sync clients, mobile apps |
| Immich / PhotoPrism | Photo libraries | Any file type, folders kept as they are, archives, connections | EXIF/GPS, timeline, map, faces, CLIP/OCR search, albums, memories, live photos, stacks, PWA |
| Jellyfin / Plex | Media servers | Files as they are, no metadata scraping | Watched state + resume, audio/subtitle tracks, DLNA, casting, music libraries |
| Stash | Video organiser | General-purpose | Ratings, play counts, markers (scene bookmarks), statistics |
| Czkawka / dupeGuru | Cleanup tools | Web, multi-user | Similar images and music, empty folders/files, broken files, bad extensions |
| Spacedrive | Index of everything | Shipping and stable | Integrity checks, offline drives searchable, preview of operations |
| Everything / WizTree | Desktop tools | Web, rights | Instant name search, treemap of space used |

## Effort and value scale

- **Effort:** **S** client only, or one endpoint and no schema change. **M** a new table or column (migration on
  SQLite, SQL Server and PostgreSQL), endpoints, UI, docs and tests. **L** a new subsystem (worker, cache, protocol).
  **XL** a new heavy runtime dependency or compute (ML models, native libraries).
- **Value:** how much it changes daily use for SFE's users (a household browsing a large media library).
- **Common to every item** (not repeated below): a right for each new action (`RightCatalog`, [rights](../features/rights.md));
  migration path ([production-upgrades](production-upgrades.md)); nothing proportional to a folder or the index per
  request ([scale](scale.md)); user docs with screenshots; texts through the `user-texts` skill; .NET + client tests,
  e2e for phone changes.

---

## A. Sharing and working together

### A1. Public share links for files and folders — M/L · Value: very high

**Seen in:** every competitor (Nextcloud, FileBrowser Quantum, copyparty, Immich, Seafile, Filestash, Cloudreve).
SFE's share links only serve external players.
**What:** "Share" on a file, folder, selection or search gives a link that someone with no account can open: a
small gallery/listing page with the viewer and download. Options: expiry, password, download limit, allow download
yes/no, show a folder's sub-folders, allow uploads.
**What it entails:**
- Data: extend `ShareLinks` (target kind, path or file id, options, password hash, counters, created by) with a
  migration. Links follow renames ([path-moves](../features/path-moves.md)) and die when the target goes.
- Server: an anonymous route group (`/s/{token}`) with its own rate limits; access is checked at every request
  against the owner's *current* rights and folder rules, so a link never gives more than its owner has now. Content
  is served sandboxed as library content is today.
- Client: a lazy `share` route with a stripped-down listing and viewer (no sidebar, no admin), a share dialog, and
  a "My shares" page for the owner and for administrators (extending My account › Share links).
- Security: a new attack surface on the internet. Ties into the exposure check (warn when shares are on but
  https isn't), a setting to turn shares off per space, audit log lines, and an item in the next security audit.

### A2. Upload-only links ("file drop") — S after A1 · Value: high

**Seen in:** Nextcloud "file drop", copyparty write-only folders, FileBrowser Quantum share upload permission.
**What:** a share link that only receives files (a guest sends the holiday photos into a folder), without seeing
what is already there.
**What it entails:** a share option on A1; reuse resumable uploads (`Uploads`) under the share's token; names that
clash are kept as both copies; a size quota per link; notify the owner (notification centre).

### A3. Albums / collections — M · Value: high

**Seen in:** Immich, PhotoPrism, Google Photos, Lychee, Piwigo, Eagle, FileRun "share collections".
**What:** an ordered, named set of files from any folders (and connections), with a cover, opened like a folder.
Unlike tags, it has an order and a cover, and it can be shared as one link (A1).
**What it entails:** `Collections` + `CollectionItems` (file id, position) tables; items keyed by the index's
file identity, so they survive moves (reuse [missing-files](../features/missing-files.md) relinking). Keyset paging
for large collections. Client: "Add to collection" in item menu/selection bar, a collection page that reuses the
listing, drag to reorder. Alternative: make a collection a tag with an order and cover, which is cheaper but mixes
two ideas. Decide in the plan.

### A4. Favourites, ratings and colour labels — S/M · Value: high

**Seen in:** digiKam, Lightroom, Eagle, Stash (ratings), Immich and Nextcloud (favourites), macOS Finder (colours).
**What:** star a file in one click (heart on the tile), a 0–5 rating (keys `0`–`5` in the viewer, as in
Lightroom), and searches `fav:`, `rating:>=4`.
**What it entails:** per-account, not shared (a favourite is personal): `FileMarks` (user, file id, favourite,
rating) table, or built-in per-user tags if the tag model can carry an owner. New search terms in `Core/Search/`
plus their explanation ([search-explain](../features/search-explain.md)); a sidebar entry "Favourites"; dashboard
widget. Ratings shared by the household could be a space setting.

### A5. Comments and descriptions — M · Value: medium

**Seen in:** Nextcloud comments, Filestash, FileRun, copyparty `descript.ion`, Piwigo captions.
**What:** a text description on a file or folder (shown under the viewer, searchable `desc:`), optionally a
thread of comments with author and date.
**What it entails:** `FileNotes` table keyed by file id; Markdown rendered with the existing safe renderer; search
term; shown in the info panel (E2). Optional: read and write `descript.ion` / XMP `dc:description` so the text also
lives with the files (see C9).

### A6. Activity feed — M · Value: medium

**Seen in:** Nextcloud Activity, FileBrowser Quantum activity log, Spacedrive history, copyparty recent uploads.
**What:** a readable "what happened" stream for users: who added, moved, deleted or tagged what, per folder and
for the whole space, filtered to what the reader may see.
**What it entails:** the audit log already records actions. Add a user-facing projection: an `Activity` table
(capped, pruned by a task) written by file jobs, uploads and tags; filter by folder rights at read time; a page and
a dashboard widget "Recently added". Keep it apart from the admin log.

---

## B. Photos and videos: metadata and discovery

### B1. Photo metadata (EXIF / XMP / IPTC) in the index — M/L · Value: very high

**Seen in:** Immich, PhotoPrism, digiKam, Lychee, Piwigo, Nextcloud Memories, copyparty.
**What:** read the date taken, camera, lens, exposure, GPS, title, keywords and rating. Show them in an info panel,
sort by date taken, and search `taken:2024-07`, `camera:"X100V"`, `iso:>3200`, `gps:yes`. Today SFE reads only
the size and orientation (`MediaDimensions`).
**What it entails:**
- Library: [MetadataExtractor](https://github.com/drewnoakes/metadata-extractor-dotnet) (Apache-2.0, pure .NET, reads
  JPEG/HEIC/TIFF/RAW/PNG/WebP/MP4/MOV). It costs one extra read of the file header per picture at scan time.
- Data: typed columns on the index for the values that are searched and sorted (`TakenAt`, `CameraMake/Model`,
  `Latitude/Longitude`), with indexes for keyset sorting; the rest is read on demand for the panel (no blob per file).
- Upgrade: existing indexes have no values, so a background "read photo details" task fills them in batches and
  can be resumed; listings work meanwhile.
- Search: new terms, a "Date taken" sort with keyset cursors ([search-sort](../features/search-sort.md)).
- Foundation for B2, B3, B4, C6.

### B2. Timeline view with a scrubbable date bar — M · Value: high

**Seen in:** Immich, Google Photos, PhotoPrism, Nextcloud Memories.
**What:** all photos/videos of a folder tree or search grouped by day/month, newest first, with a right-hand
scrollbar labelled by year/month that jumps anywhere at once.
**What it entails:** needs B1. Server: a "buckets" endpoint (count per month for the scope, cached like tag counts)
and keyset pages by `TakenAt`. Client: a virtual list that knows each month's height from the bucket counts before
loading, so the scrollbar is exact without loading millions of rows. This is what makes Immich's scrolling feel
instant, and it fits SFE's scale rule.

### B3. Map of photos, fully local — L · Value: medium

**Seen in:** Immich, PhotoPrism ("Places"), Nextcloud Memories, digiKam.
**What:** photos as clustered points on a world map; select an area to search it; place names (`place:Lisbon`).
**What it entails:** needs B1. The [fully-local](fully-local.md) rule forbids online tiles, so:
- bundle a low-detail vector world map (Natural Earth / a small PMTiles file, a few MB, served by SFE) and draw it
  with a bundled MapLibre (lazy chunk, heavy: check [bundle-size](bundle-size.md));
- optionally let the administrator point to a PMTiles file they download for street-level detail;
- place names from an offline GeoNames cities file (~3 MB) with a nearest-city lookup at scan time;
- clustering on the server (grid per zoom level) so millions of points never reach the browser.

### B4. "On this day" memories — S after B1 · Value: medium

**Seen in:** Immich, Google Photos, Nextcloud Memories.
**What:** a dashboard widget showing photos taken on this date in earlier years.
**What it entails:** one indexed query on the month and day of `TakenAt` (a computed column or day-of-year column
to stay index-friendly on all three databases); a new dashboard widget.

### B5. Similar pictures (perceptual hash) — M · Value: high

**Seen in:** Czkawka, dupeGuru, digiKam, Immich (duplicate detection by CLIP).
**What:** find resized, re-encoded, slightly cropped or watermarked copies of the same picture, as SFE already does
for videos.
**What it entails:** a 64-bit dHash/pHash computed from the thumbnail SFE already makes (no extra decode); stored on
the index; matching with Hamming distance using BK-tree or multi-index buckets (never all-pairs). Reuse the
similar-videos UI and the duplicate remover. Migration: column + backfill task.

### B6. Faces, objects, smart search and OCR (local machine learning) — XL · Value: high, cost high

**Seen in:** Immich (CLIP, faces, OCR), PhotoPrism (labels, faces), LibrePhotos, Synology Photos.
**What:** "beach at sunset" finds the right pictures, the people are grouped by face, and text in images and scans
can be searched.
**What it entails:**
- Models run locally: ONNX Runtime for .NET (CPU, optionally DirectML/CUDA/ROCm). Models (CLIP ViT-B/32 ~150 MB,
  a face detector + embedder, PaddleOCR) are too big for the image, so the administrator downloads them once.
  Keep "nothing leaves the network": a download button with a checksum, or files the admin places.
- An optional worker ("SFE ML") with its own queue and schedule. It works through the library in batches and pauses
  under load. Many SFE installs run on Raspberry Pi, where it stays off.
- Vector search: embeddings (512 floats) per picture. pgvector on PostgreSQL. On SQLite/SQL Server either
  sqlite-vec / SQL Server 2025 vectors, or an in-process HNSW index file in the work folder. One design for three
  providers is the main difficulty.
- Faces: clusters, naming, merge/split UI, privacy (per space, off by default).
- Recommendation: OCR first (most useful for scanned documents, smallest model), then CLIP, then faces.

### B7. HEIC, RAW, PSD and other formats — S to M each · Value: high (HEIC), medium (rest)

**Seen in:** Immich, PhotoPrism, copyparty, FileBrowser Quantum (office, 3D), digiKam.
**What and what it entails:**
- **HEIC/HEIF** (every iPhone photo): thumbnails and viewing through ffmpeg (already present) or libheif; serve a
  converted JPEG/WebP to browsers that can't show HEIC (all but Safari). Cache like thumbnails.
- **RAW** (CR2/CR3/NEF/ARW/DNG/RAF…): extract the embedded full-size JPEG preview (fast, no decoder needed, via
  MetadataExtractor offsets); show it in the viewer with a "RAW" mark.
- **Pairs and stacks**: group `IMG_1.CR2` + `IMG_1.JPG`, bursts and Live Photos (`.HEIC` + `.MOV`) as one tile
  with a stack badge; hover plays the motion part (Immich, PhotoPrism). Done at listing time by name pattern, which
  costs nothing extra.
- **Office documents** (DOCX/XLSX/PPTX/ODT): client-side preview with bundled libraries (docx-preview, SheetJS),
  lazy-loaded; thumbnails from the document's embedded thumbnail (`docProps/thumbnail.jpeg`), which SFE can already
  read since these are zips.
- **3D models** (glTF/GLB/STL/OBJ): three.js viewer, lazy chunk.
- **PSD/AI/EPS**: embedded preview image. **SVG**: thumbnail made safely (rasterised on the server).
- **Audio**: cover art as thumbnail (see C2), waveform/spectrogram thumbnail through ffmpeg (copyparty).

### B8. Slideshow — S · Value: medium

**Seen in:** PhotoPrism, Immich, Piwigo, Lychee, every desktop viewer.
**What:** play the folder/search/collection as a slideshow: interval, shuffle, include videos (play them through),
cross-fade, full screen, screen kept awake (Wake Lock API), keys to pause.
**What it entails:** client only, on top of the viewer's next/previous and the listing's paging; prefetch the next
picture; a setting for the default interval.

---

## C. Video, music and reading

### C1. Watched state and resume position — M · Value: high

**Seen in:** Jellyfin, Plex, Emby, Stash, Kavita/Komga (reading progress).
**What:** a video continues where you stopped; tiles show a progress bar and a "watched" tick; "Continue watching"
on the dashboard; search `watched:no`. The same works for audio books, PDF and EPUB pages.
**What it entails:** `PlaybackStates` (user, file id, position, duration, finished, updated) table; the player
reports its position every ~15 s and on pause, throttled on the server; attached to listings like tags are (batch
lookup per page). Dashboard widget, search term, "mark as watched / unwatched" in menus. Per account.

### C2. Music: audio tags, cover art, queue and playlists — M/L · Value: high for music users

**Seen in:** copyparty (ID3 search, m3u8 playlists, OS media controls), Navidrome, Jellyfin, Nextcloud Music.
**What:** read artist/album/title/track/year/genre; cover art as the file's and folder's picture; search `artist:`;
a play queue that keeps playing while you browse; play a folder; shuffle/repeat; read and write `.m3u8` playlists;
lock-screen and keyboard media keys.
**What it entails:**
- Tags: ATL.NET (MIT, pure .NET) at scan time; indexed columns for artist/album; backfill task.
- Player: a persistent mini player outside the router outlet (it survives navigation); the Media Session API for
  OS controls; gapless playback with two audio elements.
- Playlists: m3u8 files are text in the library, so no new storage is needed. Parse them, resolve their relative
  paths, and save the queue as one. This keeps the "your folders stay as they are" principle.
- Optional later: a Subsonic-compatible API so phone music apps (Symfonium, DSub) can play the library. This is a
  large but well-defined protocol.

### C3. Video tracks, chapters, speed and markers — M · Value: medium

**Seen in:** Jellyfin, Plex, Stash (markers), mpv.
**What:** choose the audio track and subtitle track of an MKV, show its embedded subtitles (extracted by ffmpeg to
WebVTT), chapters on the timeline, playback speed, A-B loop, and user markers ("best scene at 12:34").
**What it entails:** ffprobe already runs; expose streams and chapters; track switching needs the stream
conversion ([video-streams](../features/video-streams.md)) to map the chosen audio track; subtitle extraction cached
like trickplay; markers as a small table (user or shared, file id, time, label) shown on the trickplay bar.

### C4. Comic and manga reader — S/M · Value: medium

**Seen in:** Komga, Kavita, copyparty (cbz reader), YACReader.
**What:** CBZ/CBR/CB7 and folders of images opened in reading mode: page by page or vertical scroll, double page,
right-to-left, fit width, remembering the page (C1).
**What it entails:** SFE already reads these archives and serves entries. Add a reader component in `app/formats/`
that pages through the entries in natural sort order, prefetches pages, and uses the archive's first image as its
thumbnail (likely already).

### C5. OPDS catalogue for e-readers — S/M · Value: medium

**Seen in:** copyparty, Calibre-web, Kavita, Komga.
**What:** e-reader apps (KOReader, Moon+ Reader, Thorium) browse and download EPUB/PDF/CBZ from SFE.
**What it entails:** an OPDS 1.2 Atom feed per folder and a search feed, authenticated with access tokens (basic
auth with token as password, since readers can't do cookies); a right; paged by keyset.

### C6. Casting and TV playback — M · Value: medium

**Seen in:** Jellyfin, Plex (Chromecast, DLNA), Filestash (Chromecast).
**What:** play a video on the TV.
**What it entails:**
- Google's Cast SDK is loaded from Google, which breaks the fully-local rule, so leave it out.
- Instead: the browser's Remote Playback API (Chrome on Android casts a `<video>` without the SDK) and AirPlay in
  Safari (`x-webkit-airplay`). Both are small client changes using the external-player file tokens.
- **DLNA/UPnP media server** (TVs, consoles find SFE on the network): a separate L-sized server-side service with
  SSDP discovery and a content directory per space, opt-in, read-only, no sign-in (so limited to a chosen folder).

---

## D. Search and organisation

### D1. Filter panel and autocomplete for search — M · Value: high

**Seen in:** PhotoPrism filters, Immich search v2 (AND/OR), Eagle, Nextcloud, Everything.
**What:** a panel beside the search box with type, date range, size, resolution, duration, tags (and later rating,
camera, place), each showing how many results it would give; the search box completes tag names and terms as you
type. Many people never learn a query language.
**What it entails:** the panel writes the existing query language, so the server does not change (the search
explanation shows what it built). Facet counts must be cheap: compute them only on demand for the current query,
with a cap and a timeout, or skip counts above a threshold. A `GET api/search/suggest` endpoint for completions
(tags by prefix, term names, recent searches).

### D2. Saved searches ("smart folders") — S · Value: medium

**Seen in:** macOS smart folders, Eagle smart folders, Everything bookmarks, Gmail filters.
**What:** save a search under a name. It appears in the sidebar and on the dashboard with its live count, and it
can be tagged (scope tagging), shared and opened like a folder.
**What it entails:** quick links hold paths today; either let a quick link hold a search query, or add a
`SavedSearches` table (user, name, query, sort). Count cached briefly.

### D3. Full-text search inside documents — L · Value: medium/high

**Seen in:** Nextcloud full-text search, Filestash, Seafile Pro, Paperless-ngx, Everything (`content:`), DocFetcher.
**What:** find words inside text, Markdown, PDF, DOCX/ODT, EPUB, subtitles; results show the matching snippet.
**What it entails:** text extraction at scan time (PdfPig for PDF, OpenXML for Office; OCR from B6 for scans).
Storage: three database providers have three full-text engines (FTS5, SQL Server full-text, `tsvector`), so one
embedded Lucene.NET index in the work folder is simpler and the same everywhere. Updated with the scan and change
feed, size-capped per file, rebuilt by a task. A `text:` search term combined with the other terms by file id.

### D4. Library health tools — S each · Value: medium

**Seen in:** Czkawka, dupeGuru, FSlint, WizTree.
**What:** ready-made searches/reports: empty folders, empty files, biggest files, files whose content does not
match their extension, broken/unreadable media (ffprobe fails, truncated JPEG), broken links, temporary files
(`*.tmp`, `Thumbs.db`, `.DS_Store`), names that other systems refuse.
**What it entails:** most are query terms over the index (`size:0`, `empty:yes`, `badext:yes`) plus a flag set
during scans (content sniffing exists in `MediaSniffer`, file name rules in `FileNames`). A "Library health" page
groups them, each with "select all → trash".

### D5. Storage analyser (treemap) — M · Value: medium

**Seen in:** WizTree, WinDirStat, ncdu, Filelight, DaisyDisk.
**What:** a treemap or sunburst of where space goes in a folder tree, drill-down by clicking, coloured by type.
**What it entails:** folder totals from the index (aggregated per folder during the scan, stored, so the view does
not sum millions of rows per request); a lazy chart chunk (treemap drawn on canvas); "Open folder" / "Find large
files" from a block.

### D6. Workflows: rules that act on new files — L · Value: high

**Seen in:** Immich workflows (3.0–3.4), PhotoPrism import, Hazel (macOS), Nextcloud Flow, copyparty event hooks.
**What:** "when a file arrives in *Inbox* (upload, sync or scan), and it is a photo, then move it to
`Photos/{taken:yyyy}/{taken:MM}`, tag it *To sort*, and tell me". Triggers, filters (the search language) and
actions (move, copy, tag, rename by pattern, compress, notify, call a webhook).
**What it entails:** a rule engine on top of the existing task system; triggers from uploads, the change feed and
scans; filters evaluated with the search code on a single file; actions reusing file jobs (so undo, trash and
partial-file rules still apply); a dry run that shows what each rule would do (as sync jobs have); a run log. Rights:
rules run with their author's rights at run time. Webhooks need outbound host limits like connections
(`AllowedHosts`).

### D7. Tags that travel with the files (sidecars / XMP) — M · Value: medium

**Seen in:** TagSpaces (sidecar files), digiKam and Lightroom (XMP sidecars, embedded keywords), Hydrus (export).
**What:** write SFE's tags, ratings and descriptions into XMP sidecars (`photo.jpg.xmp`) or embedded keywords, and
read keywords back at scan time, so other programs see them and they survive leaving SFE.
**What it entails:** an export/import task (opt-in, per space), never writing into files without being asked;
mapping hierarchical tags to `lr:hierarchicalSubject`; conflict rules when both sides changed. It fits SFE's
promise that "your folders stay as they are", because the metadata no longer lives only in SFE's database.

---

## E. Browsing and interface

### E1. Folder tree pane — M · Value: high

**Seen in:** copyparty navpane, Windows Explorer, Finder sidebar, Nextcloud, Total Commander. SFE has breadcrumbs,
quick links and up/previous/next folder, but no tree.
**What:** a collapsible tree on the left, loading sub-folders when opened, showing where you are, and a drop target
for moves.
**What it entails:** a "children folders only" endpoint (paged, folders only; the listing already separates them);
virtual scrolling for folders with thousands of children; remembered open state per browser; hidden on phones
(sheet instead). Drag and drop reuses `DRAG_ITEMS` and the move jobs.

### E2. Details panel — M · Value: high

**Seen in:** Nextcloud sidebar, Windows preview pane, Finder inspector, Eagle, Immich info panel.
**What:** select a file and a right-hand panel shows its preview, properties, metadata (B1), tags, rating (A4),
description (A5), versions, shares and activity, all without opening the viewer. Editable in place.
**What it entails:** client mostly (`properties` sheet already gathers much of this); one combined "file details"
endpoint to avoid six requests; the panel's width remembered; keyboard `I` / `Alt+Enter` to toggle; on phones the
existing sheet.

### E3. Command palette and shortcut sheet — S · Value: medium

**Seen in:** VS Code, Linear, GitHub (Ctrl+K), Stash (`Shift+?`), Gmail (`?`).
**What:** `Ctrl+K` opens one box to jump to a folder (recent and quick links first), run an action ("New folder",
"Scan this folder", "Open trash"), or search. `?` shows every keyboard shortcut of the current page.
**What it entails:** a registry of actions (the context menu and admin search already list many: reuse
`admin-search` indexing), a folder-name lookup (D1's suggest endpoint), and a shortcut list generated from the key
handlers so it can't drift.

### E4. Two panes side by side — M · Value: medium

**Seen in:** Total Commander, Double Commander, Cloud Commander, Midnight Commander, Filestash.
**What:** two listings at once (library ↔ library, or library ↔ Dropbox), copy/move with F5/F6, compare folders.
**What it entails:** the listing state is per page today (`ListingStore`); two instances need it scoped to a pane.
That is a structural change to `app/library/`, so the readability refactoring should land first. Desktop only.

### E5. Justified grid and tile size slider — S/M · Value: medium

**Seen in:** Immich, Google Photos, Flickr (justified rows), Finder and Eagle (size slider).
**What:** a photo layout where each row is filled with pictures at their own aspect ratio (no cropping), plus a
slider to change tile size in any grid.
**What it entails:** needs width/height per item before layout, which SFE already indexes ([resolution](../features/resolution.md)).
Row-building in the client with the virtual scrolling; unindexed items fall back to a square. Size kept per browser.

### E6. Rubber-band selection and touch gestures — S · Value: medium

**Seen in:** every desktop file manager; Google Photos (drag to select on touch).
**What:** drag a rectangle to select tiles; on phones, long-press then slide to select a run; swipe in the viewer
to close or show details.
**What it entails:** client only, on top of `ListingStore` selection; careful with the existing drag-and-drop and
infinite scroll (auto-scroll while selecting).

### E7. Installable app (PWA) with share target — M · Value: high on phones

**Seen in:** PhotoPrism, Immich web, Nextcloud, many self-hosted apps.
**What:** "Install SFE" on phones and desktops (own window and icon, no browser bars); on Android, SFE appears in the
system share sheet, so sharing photos from the gallery uploads them into a chosen folder.
**What it entails:** a web manifest and a service worker. The worker caches only the app shell, never API answers
or library files, to keep rights and freshness right. It must be updated carefully at version changes (the
migration page). The share target receives a POST in the worker, which hands the files to the upload code. Test on
Android Chrome and iOS Safari (iOS has no share target).

### E8. Phone backup, through standard apps — S after F1 · Value: high

**Seen in:** Immich and PhotoPrism (own app or PhotoSync), Nextcloud (auto upload), Seafile.
**What:** photos from phones arrive in SFE automatically.
**What it entails:** a native app is out of scope (XL, two stores). With the WebDAV server (F1), the existing apps
PhotoSync, FolderSync, Nextcloud-compatible clients and Möbius Sync do it already. Document the setup per app with an
access token and a home folder target, and add a "Phones" help page. Optional: per-account "camera uploads" folder
with date sorting via D6.

### E9. Languages — M per first language, S after · Value: high outside English speakers

**Seen in:** Immich (Weblate, 60+ languages), copyparty, Czkawka, PhotoPrism.
**What:** ship the first translations, a language setting per account (browser default), and dates and numbers in
the user's locale.
**What it entails:** the texts are already marked ([translations](translations.md)); decide between per-language
builds and runtime loading; translate `docs/` too or keep docs in English; server problem details and e-mails
need the same treatment. A self-hosted Weblate or plain `.xlf` pull requests for contributors.

### E10. Branding and accent colour — S · Value: low/medium

**Seen in:** FileBrowser Quantum, Nextcloud theming, Seafile.
**What:** a server name, logo, accent colour and sign-in background chosen by the administrator.
**What it entails:** server settings plus uploaded image files in the work folder; CSS custom properties set before
first paint (as the theme already does); contrast check on the chosen colour.

### E11. Accessibility pass — M · Value: medium (required for some users)

**Seen in:** Nextcloud (WCAG 2.1 AA target), GitHub.
**What:** keyboard paths through every dialog, focus visible, screen-reader names on icon buttons, contrast in both
themes, reduced motion.
**What it entails:** add axe-core checks to the Playwright suite (bundled locally), fix what they find, add a
rule to [frontend](frontend.md). Translation of `aria-label`s is already planned in i18n.

### E12. Statistics page — S/M · Value: low/medium

**Seen in:** Stash, PhotoPrism, Jellyfin, Immich (server stats).
**What:** what the library holds: files by type, by year taken, by size, growth over time, top tags, largest folders.
**What it entails:** a nightly task writes the numbers to a small table (never computed per request on millions of
files); a page and dashboard widgets drawn with a lazy chart chunk.

---

## F. Protocols, sign-in and administration

### F1. WebDAV server for the libraries — L · Value: very high

**Seen in:** copyparty, Nextcloud, Seafile, PhotoPrism, FileBrowser Quantum, Filestash.
**What:** mount SFE as a network drive in Windows Explorer, Finder, Linux file managers and phone apps (Infuse, VLC,
nPlayer, PhotoSync, FolderSync, KOReader), with the same accounts, rights, trash and versions.
**What it entails:** a `/dav/{space}/` endpoint implementing WebDAV class 1+2 (PROPFIND paged, GET with ranges,
PUT streamed via the partial-file mechanism, MKCOL, MOVE/COPY via file jobs, DELETE to trash, LOCK for Office and
Finder). Auth: access tokens as basic-auth passwords ("app passwords"), since clients can't do the second step.
Every request goes through `FolderPolicy`. Windows quirks (the WebClient's 50 MB limit, https requirement) need a
help page. A PROPFIND on a huge folder must stream, never buffer. SFE already has WebDAV *client* code to test
against. SFTP and SMB servers are possible later, but WebDAV covers most clients.

### F2. Single sign-on (OIDC) and proxy sign-in — M · Value: high for home-lab users

**Seen in:** FileBrowser Quantum (OIDC, LDAP, JWT, proxy), Immich (OAuth), Nextcloud, Jellyfin (plugins).
**What:** sign in with Authentik, Authelia, Keycloak, Pocket ID, Zitadel or Google; optionally trust a header set
by an authenticating reverse proxy.
**What it entails:** `IUserDirectory` was designed for this. ASP.NET Core's OpenID Connect handler; accounts
created or linked on first sign-in, groups mapped from claims to SFE groups; the second step left to the identity
provider; settings on the System page with a "test" button. Proxy headers only from `TrustedProxies`
(security audit item). Recovery: a local administrator always keeps working.

### F3. Passkeys — S/M · Value: medium

**Seen in:** GitHub, Google, Bitwarden, increasingly self-hosted apps; ASP.NET Core 10 Identity has passkey
support built in.
**What:** sign in with the phone's or computer's passkey instead of a password, or as the second step.
**What it entails:** a `Passkeys` table (credential id, public key, counter, name) and WebAuthn ceremonies
(the .NET 10 APIs, or a small library); My account page to add/remove; works only over https or localhost.

### F4. LDAP / Active Directory — M · Value: low/medium

**Seen in:** FileBrowser Quantum, Nextcloud, Seafile, Jellyfin.
**What:** sign in with directory accounts; groups from the directory.
**What it entails:** a second `IUserDirectory` (System.DirectoryServices.Protocols, cross-platform), bind + search,
group sync on sign-in. Lower priority than F2 for households.

### F5. Quotas — M · Value: medium

**Seen in:** FileBrowser Quantum, Nextcloud, Seafile.
**What:** limit how much an account (or a home folder) may upload.
**What it entails:** usage per account kept up to date by uploads, moves and deletes, plus a recount task (the
index has sizes per path). Checked before an upload starts and when chunks arrive; shown on the storage bar.

### F6. More connection providers: S3, SMB, OneDrive — M each · Value: medium

**Seen in:** Filestash, Nextcloud external storage, rclone, Cloudreve.
**What and what it entails:** S3-compatible storage (AWS, Backblaze B2, MinIO, Wasabi, Garage) via the AWS SDK;
SMB shares without mounting (SMBLibrary); OneDrive via Microsoft Graph. Each implements `IConnectionProvider` and
passes the contract tests ([connection-providers](../features/connection-providers.md)), with a check tool in
`agents/tools/`.

### F7. Webhooks and event hooks — S/M · Value: medium

**Seen in:** copyparty event hooks, Immich workflows, Nextcloud Flow, Gitea.
**What:** POST a JSON event to a URL (Home Assistant, ntfy, Gotify, n8n) when files are added, a scan or sync
ends, a task fails, or someone signs in from a new place.
**What it entails:** a `Webhooks` table, signed payloads (HMAC), retries with back-off in the task system, outbound
limits like connections (`AllowedHosts`, no private addresses unless allowed). Also an action of D6.

### F8. Metrics and health for administrators — S · Value: low/medium

**Seen in:** FileBrowser Quantum, Immich, Jellyfin, most Go/Rust servers.
**What:** `/health` for Docker and Kubernetes, and an optional Prometheus `/metrics` (request counts, task queue
lengths, scan rates, cache sizes).
**What it entails:** ASP.NET Core health checks + OpenTelemetry Prometheus exporter, off by default, behind a token
or local only.

### F9. QR code and local discovery — S · Value: low/medium

**Seen in:** copyparty (QR code, mDNS, SSDP).
**What:** the administration overview shows a QR code to open SFE on a phone; SFE announces itself as
`sfe.local` on the network.
**What it entails:** a QR code drawn in the browser by a bundled library; mDNS announcement (Makaretu.Dns or a small
responder), opt-in, Local mode only.

---

## G. Data safety

### G1. Integrity check (bit rot) — M · Value: medium

**Seen in:** Spacedrive, ZFS/Btrfs scrub, digiKam (database checks), Snapraid.
**What:** a scheduled task re-reads files and compares a full checksum with the one stored; it reports files whose
content changed while their date and size did not (silent corruption), and pictures/videos that no longer decode.
**What it entails:** a full-content hash per file (xxHash3/BLAKE3, stored once; today's fingerprint reads only
parts of the file), a slow resumable task with a speed limit, a report page with the damaged files and where
another copy exists (duplicates).

### G2. Offline drives stay searchable — M/L · Value: medium

**Seen in:** Spacedrive, WinCatalog, Cathy, NeoFinder.
**What:** a library folder on a USB drive or a NAS that is switched off stays in the index: search finds its files
(marked "offline"), with their thumbnails, and nothing is reported missing.
**What it entails:** a per-root "may be offline" flag; scans skip, rather than remove, roots that are not reachable;
listings and viewers show a clear "this drive is not connected" state; thumbnails kept in the cache.

---

## What not to copy

- **Online metadata scrapers** (Stash, Jellyfin, Plex agents): they send file names out, against "fully local".
  Local metadata (B1, C2) gives most of the value.
- **Google Cast SDK, online maps, geocoding services, web fonts:** external URLs in the client (see C6, B3).
- **Native mobile apps:** two stores and two code bases for what a PWA (E7) and WebDAV (F1, E8) give.
- **Two-way desktop sync client** (Nextcloud, Seafile): sync jobs exist on the server; desktop users can mount
  WebDAV or use Syncthing on the same folders.
- **Running shell commands from the UI** (old File Browser): FileBrowser Quantum removed it as a security risk;
  workflows (D6) with fixed actions cover the need.
- **Import into a managed storage layout** (Immich, PhotoPrism originals): SFE's value is leaving folders as they are.

## Suggested order

1. **Quick wins (S):** slideshow (B8), favourites/ratings (A4), saved searches (D2), shortcut sheet and command
   palette (E3), health reports (D4), "On this day" once B1 lands (B4), QR code (F9).
2. **Biggest gaps against competitors:** public shares + file drop (A1, A2), WebDAV server (F1, enables E8), OIDC
   (F2), photo metadata + timeline (B1, B2), folder tree and details panel (E1, E2), PWA (E7).
3. **Media depth:** watched state/resume (C1), HEIC/RAW/stacks (B7), similar pictures (B5), music (C2), comics
   (C4), filter panel (D1).
4. **Larger projects:** workflows (D6), full-text search (D3), map (B3), integrity (G1), local ML (B6), languages
   (E9).

## Sources

- Repositories (cloned 2026-12-04): [copyparty](https://github.com/9001/copyparty),
  [FileBrowser Quantum](https://github.com/gtsteffaniak/filebrowser) (incl. its comparison chart),
  [Immich](https://github.com/immich-app/immich), [PhotoPrism](https://github.com/photoprism/photoprism),
  [Stash](https://github.com/stashapp/stash), [Czkawka](https://github.com/qarmin/czkawka),
  [TagSpaces](https://github.com/tagspaces/tagspaces), [Spacedrive](https://github.com/spacedriveapp/spacedrive).
- File Browser archived: [Linuxiac](https://linuxiac.com/popular-self-hosted-file-manager-file-browser-is-shutting-down/),
  [jacar.es](https://jacar.es/en/file-browser-archived-alternatives/).
- Immich 2026: [v3.4.0 release](https://immich.app/blog/v3.4.0-release),
  [3.0 workflows](https://alternativeto.net/news/2026/7/immich-3-0-adds-non-destructive-editing-and-ocr-on-mobile-workflows-and-improved-backups/),
  [3.2 search API](https://alternativeto.net/news/2026/9/immich-3-2-debuts-new-search-api-cluster-groups-workflows-expansion-and-much-more/).
- Landscape: [Cloudreve vs Nextcloud, Seafile, FileBrowser, Immich](https://computingforgeeks.com/cloudreve-vs-nextcloud-seafile-filebrowser-immich/),
  [copyparty alternatives](https://alternativeto.net/software/copyparty/).

# 4. Photo metadata, timeline, memories, map

Research items B1, B2, B4, B3 ([research](../feature-research-2026-12.md)). Seen in Immich, PhotoPrism, digiKam,
Nextcloud Memories (AGPL/GPL): **clean room**, from the EXIF, XMP and IPTC specifications
([clean-room](../clean-room.md)). Every step also follows the list in the [README](README.md).

## B1. EXIF / XMP / IPTC in the index — M/L

- [x] **B1.1 Reader.** MetadataExtractor (Apache-2.0; check the version's licence) behind a small `PhotoDetails`
  reader in `Core/Indexing/`: date taken (with offset when known), camera make/model, lens, exposure, ISO, focal
  length, GPS, title, keywords, rating. One header read per picture/video at scan time, next to `MediaDimensions`.
  Tests on committed samples with known tags (`tests/samples/`, through `update-samples.mjs`; a JPEG, HEIC, MP4,
  a RAW if small).
- [x] **B1.2 Columns and migration.** Typed columns for what is searched and sorted (`TakenAt`, `CameraMake`,
  `CameraModel`, `Latitude`, `Longitude`, `Iso`), indexes for keyset sorting; the rest read on demand. Migration on
  the three providers; no blob per file.
- [x] **B1.3 Backfill task.** "Read photo details": batches, resumable, low priority, a progress line; listings work
  meanwhile; scans fill new files.
  B1.1–B1.3 done 2026-12-06 ([photo-details](../../features/photo-details.md); `da966d55`, `9b3c2daa`, migration
  `PhotoDetails`): MetadataExtractor 2.9.3 (Apache-2.0) + XmpCore (BSD-3); reads bounded to 16 MB / 10 s; columns
  `TakenAt` (**local clock time where taken**, not UTC; `TakenAtOffset` minutes when the file says), `CameraMake`,
  `CameraModel`, `Latitude`, `Longitude`, `Iso`, `DetailsVersion` (null = not read; raise the reader's version to
  read all again); `IX_Files_TakenAt` (value only, no path tie-breaker, like Duration/Rating),
  `IX_Files_Extension_DetailsVersion_Id`; the file's own rating goes to `Files.Rating` only at the first read and
  only when it is null; `PhotoDetailsWorker` starts the task by itself 2 minutes after a space starts when files are
  due (no upgrade step). No HEIC sample (ffmpeg can't write HEIF); Android's `©xyz` place not read.
- [x] **B1.4 Search and sort.** `taken:2024-07`, `taken:>=2024`, `camera:"X100V"`, `iso:>3200`, `gps:yes`, all
  negatable; "Date taken" sort with keyset cursors; `search-explain` mirror.
- [x] **B1.5 Shown.** Properties sheet (and E2 later) shows the details; docs with screenshots.

B1.4–B1.5 done 2026-12-06 (`a500e87e`…`01038b7b`, no migration): `taken:` a year/month/day, operators, ranges
`a..b`; `camera:` in make or model (or "make model"); `iso:`, `gps:yes|no`; all negatable; connection files match
none; **Date taken** sort (dated by `TakenAt` then path, undated last; cursor `{ticks}/{path}`); `GET
files/properties/photo` reads details on demand (16 MB / 10 s), falling back to the index's columns; dates shown in
the camera's clock with `(UTC±hh:mm)` when known; coordinates as text, no map. Left: search results don't carry
`TakenAt` (tiles sorted by date taken show the modified date: B2); `search-help.png` not retaken (scene `searchBox`
fails before any shot: an existing problem).

## B2. Timeline with a scrubbable date bar — M, after B1

- [x] **B2.1 Buckets endpoint.** Count per month for a scope (folder tree or search), cached like tag counts and
  dropped on change; keyset pages by `TakenAt`.
- [x] **B2.2 Client.** A timeline view: days/months grouped, a virtual list sized from the bucket counts before
  loading, a right-hand year/month scrubber that jumps anywhere; files without a date at the end. Phones: the
  scrubber as a thumb. e2e and docs.

## B4. "On this day" — S, after B1

- [x] **B4.1** An index-friendly day-of-year (or month+day) column filled with `TakenAt`; a query for this day in
  earlier years (capped); a dashboard widget with the pictures grouped by year. Docs.

B2 and B4 done 2026-12-06 ([timeline](../../features/timeline.md); `ba7f04c5`…`138c4103`, index migration
`OnThisDay`): the timeline is a **fourth view** of the listing page (not a page), off for connections and "search
everywhere"; items are runs of the Date taken search (`picturesAndVideos=true`), a run can start at any month, months
over 600 files away start a new run; cursors always come from the server; month heights fixed from cached counts
(`TimelineCounts`, 60 s); `TakenMonthDay` is a **computed** column (month × 100 + day; stored on PostgreSQL, which
rewrites `Files` once) with `IX_Files_TakenMonthDay_TakenAt`; On this day card (`onThisDay`, 28 Feb includes 29 Feb
in common years); keys `,` `.` `<` `>`; tiles show the date taken when sorted by it. Left: day rows of their own; a
huge month entered near its end is read from its start; e2e `listing.spec:21` on landscape moved 72 px once (scan
panel from another spec suspected, not confirmed).

## B3. Map of photos, fully local — L, after B1

- [x] **B3.0 Decide the map data** (owner, 2026-12-05: bundled low-detail world **and** an optional administrator's PMTiles file): bundled low-detail world (Natural Earth, public domain) only, or also an
  administrator's PMTiles file (OpenStreetMap data: ODbL, attribution shown). MapLibre GL (BSD-3) in a lazy chunk;
  check [bundle-size](../bundle-size.md).
- [ ] **B3.1 Server clustering.** Grid clusters per zoom level for a scope, so millions of points never reach the
  browser; a cluster's pictures as a search.
- [ ] **B3.2 Map page.** Clusters, select an area to search it, open a picture. No external tile URL
  ([fully-local](../fully-local.md)).
- [ ] **B3.3 Place names.** Offline GeoNames cities file (CC BY 4.0: attribution) and a nearest-city lookup at
  scan/backfill time; `place:Lisbon`.

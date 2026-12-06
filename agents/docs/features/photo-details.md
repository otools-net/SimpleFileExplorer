# Photo details (EXIF, XMP, IPTC, QuickTime) in the index

Code: `src/Sfe.Core/Indexing/PhotoMetadata/` (`PhotoDetailsReader`, `PhotoDetails`, `ExifTags`, `XmpTags`, `IptcTags`,
`QuickTimeTags`, `TakenTime`, `Coordinates`, `BoundedReadStream`, `PhotoDetailsColumns`, `PhotoDetailsBackfill`,
`PhotoDetailsTask`), `DirectoryIndexer.Details.cs`, `MediaDimensions.Details`, `Data/PhotoDetailsModel.cs`, columns on
`FileEntry`, migration `PhotoDetails` (SQL Server and PostgreSQL), `Sfe.Api/PhotoDetailsWorker.cs`,
`BackgroundTasks.DescribePhotoDetails`; client `tasks/tasks.ts`, `notifications/task-notices.ts`. Samples:
`tests/samples/photos/` (`agents/tools/samples/make-photos.mjs`). Tests: `PhotoDetailsReaderTests`,
`TakenTimeTests`, `PhotoDetailsScanTests`. User docs: `docs/administration/background-tasks.md`, `docs/upgrading.md`.
Epic steps B1.1–B1.3 (2026-12), built from the EXIF (CIPA DC-008), XMP (ISO 16684-1), IPTC-IIM and QuickTime
specifications and MetadataExtractor's own documentation; no code of Immich, PhotoPrism or digiKam read.

## Library

- **MetadataExtractor 2.9.3** (Apache-2.0, Drew Noakes) with its dependency **XmpCore 6.1.10.1** (BSD-3-Clause, the
  licence of Adobe's XMP SDK it is ported from). Nothing else on .NET 8+.
- JPEG: `JpegMetadataReader` with the EXIF, XMP and Photoshop (IPTC) readers only: segments up to the picture data,
  the tables and the picture never read. Other files: `ImageMetadataReader` (TIFF/RAW IFDs, PNG/WebP/HEIF boxes,
  QuickTime/MP4 atoms; a video's frames are skipped by seeking). A format it doesn't know (MKV, WebM) throws: no
  details.
- **Bounds:** `BoundedReadStream` throws `PhotoReadLimitException` after 16 MB read or 10 s (`MaxBytes`, `Timeout`,
  set lower by tests); seeks are free. Any exception while parsing counts as "read, nothing found"
  (`PhotoDetails.None`): MetadataExtractor throws a plain `IOException` ("End of data reached") for a file cut short,
  so a disk failing mid-read can't be told apart. Only a file that can't be **opened** gives null (read again later).
- Traps: MetadataExtractor turns the QuickTime keys' creation date ("…+0200") into the **machine's local time**
  (`DateTimeKind.Local`): the moment is kept, the file's offset is lost. It reads Apple's keys in `moov/meta` only,
  not `moov/udta/meta` where ffmpeg writes them, nor Android's `©xyz`.

## What is read

- Date taken, in order: EXIF `DateTimeOriginal` (+ `OffsetTimeOriginal`), XMP `exif:DateTimeOriginal` /
  `photoshop:DateCreated`, IPTC 2:55 + 2:60, EXIF `DateTimeDigitized` (+ its offset), QuickTime keys, the movie
  header's `mvhd` creation time (UTC; zero dates of 1904/1970 left out). The first source with a date gives the offset
  too. Dates before 1800 and dates vaguer than a day are left out.
- Camera (EXIF IFD0, XMP `tiff:`, QuickTime keys or Android's), lens (`LensModel`, `exifEX:LensModel`, `aux:Lens`),
  exposure, f-number, ISO (`ISOSpeedRatings`, then `ISOSpeed`), focal length, GPS (EXIF GPS IFD, XMP `exif:GPS*`,
  ISO 6709 of QuickTime; exactly 0,0 is "no fix"), title (`dc:title`, IPTC object name, Windows XPTitle, QuickTime;
  never EXIF `ImageDescription`: cameras fill it with their name), keywords (`dc:subject`, IPTC, XPKeywords; once
  each, case ignored), rating (`xmp:Rating`, EXIF/Windows 0x4746; 1–5 only, 0 and -1 are none).
- Read for pictures and videos (by extension), never audio.

## Columns (`Files`)

- Searched and sorted later (B1.4): `TakenAt` (`datetime2`/`timestamp`, see below), `TakenAtOffset` (`smallint`,
  minutes east of UTC), `CameraMake`, `CameraModel` (100 characters, compared without case: `NOCASE` /
  `sfe_nocase`), `Latitude`, `Longitude` (`float`), `Iso` (`int`), and `DetailsVersion` (`int`): the
  `PhotoDetailsReader.Version` that read the row, null = not read (or the file couldn't be opened). Lens, exposure,
  f-number, focal length, title and keywords are **not stored**: read from the file when shown (B1.5); no blob per
  file.
- **`TakenAt` is the local clock time where it was taken**, not UTC (decided 2026-12-06): a photo of 23:30 on
  31 December belongs to December in a timeline and to that day in "on this day", whatever the server's zone. The
  offset, when known, is in `TakenAtOffset` (`TakenAt - offset` = UTC). A file with a local time and no offset (most
  cameras) keeps the time alone, offset null. A UTC moment without a place (the QuickTime header, and the keys since
  MetadataExtractor drops their offset) is shown on the **server's** clock (`TimeZoneInfo.Local`, as file dates are),
  with that zone's offset at the time.
- Indexes: `IX_Files_TakenAt` (the value alone, as the Duration, Pixels and Rating sorts: ties by path are rare, and a
  copy of every path would double the index); `IX_Files_Extension_DetailsVersion_Id` for the task (Id spelled out:
  PostgreSQL's indexes don't carry the key).
- Migration **`PhotoDetails`** on SQL Server and PostgreSQL; SQLite adds the nullable columns and the indexes at start
  (`DatabaseSchema`). `AddMissingSqliteColumnsAsync` now reads the design-time model and writes the column's
  `COLLATE` (the runtime model throws on `GetCollation`), so an upgraded SQLite file compares cameras without case as a
  new one does.

## Rating rule

- The rating written in a file goes to `Files.Rating` only the **first time** SFE reads the file's details, and only
  when `Files.Rating` is null: a new file in a scan (`isNew`), or a row read by the task with `DetailsVersion` null
  (a conditional `UPDATE … WHERE Rating IS NULL`, so a rating given meanwhile wins). A changed file read again by a
  scan never takes it. SFE never writes ratings into files.

## Scans

- `DirectoryIndexer` reads the details of a new or changed picture or video, and of a row the scan writes anyway
  (health flags, fingerprint) whose details are due. An unchanged, complete row is **not** read: `IsComplete` ignores
  the details, so the first scan after the upgrade costs no more than before; the task catches up.
- A row attached with its stored values gets every details column marked modified (`PhotoDetailsColumns.MarkWritten`),
  so a value the file lost is written as null. `IndexFilesAsync` (new rows) and `RefreshFileAsync` (edited content)
  read them too.

## The task "Read photo details" (`BackgroundTaskKind.PhotoDetails`)

- Rights: the task system's (`tasks.view`, `tasks.run`, `tasks.schedule`). Listed, startable, cancellable,
  schedulable; a run in the history with "N of M photos and videos read".
- Walks `IX_Files_Extension_DetailsVersion_Id` one extension (images and videos of the settings) and one due version
  at a time, 200 rows by id after the last batch's id (a file that stays due is passed), reads them one by one,
  writes the batch in one short `SaveChanges`. Never loads the index; resumable since read rows are no longer due.
  `CountDueAsync` for the progress, `AnyDueAsync` (a seek per extension) for the automatic start.
- **Runs by itself**: `PhotoDetailsWorker` (one per space, `TenantHost`) waits 2 minutes after the space starts, then
  starts it (`TaskTrigger.Automatic`) when any picture or video is due. After the update to 2.1 that is the whole
  library; later only files that couldn't be opened, or all of them again when `PhotoDetailsReader.Version` is raised
  (a reader that learnt a format). Decided rather than an upgrade step: the condition is the data itself, so it holds
  for SQLite and both migrations alike and survives the history's purge.
- Rows of another root (the library moved) are marked read with nothing.

## Search terms and the Date taken sort (B1.4)

Code: `Search/PhotoFilter`, `PhotoTerm`, `TakenPeriod`, `SearchPhotoTerms`, `ISearchableFile.PhotoDetail` /
`SortTakenAt`, `SearchPages` (`SortField.Taken`), client `search-explain/search-photo.ts`. Tests: `PhotoFilterTests`,
`SearchCombinationTests.Photos` (+ negation and sort tests in `.Terms`), `SearchSqlTests`, `RemoteIndexSearchTests`,
`search-photo.spec.ts`. Docs: `docs/reference/search-syntax.md#photo-details`, `search.md` (sort).

- Terms through `SearchQuery.AddFilter` (so `-` negates): `taken:`, `camera:`, `iso:`, `gps:yes|no`. A malformed one
  is ignored, never a word.
- `taken:` dates are a year, a month or a day (`2024`, `2024-7`, `2024-07-14`; `[0-9]` only: `\d` takes other
  scripts' digits); alone = that whole period, `<` before its start, `<=` before its end, `>` from its end, `>=`
  from its start; a range `a..b` = start of a to end of b (both required; ending before it starts is malformed). Year
  9999 refused (no next year). Compared with `TakenAt` as typed, no zone (the column is the camera's clock), on
  `IX_Files_TakenAt`. The `..` form was chosen over `taken:a-b` (dashes are in the dates) and `>=a <=b` (two terms).
- `camera:` = `LIKE %text%` on make or model, each guarded by `!= null` (else `-camera:` misses NULL rows); with a
  space also on `make + ' ' + model` ("apple iphone"). No index (as words). `iso:` like `rating:` (ops, none =
  exactly). `gps:` tests `Latitude` (always set with `Longitude`).
- Comparisons never match files without the value; the negation finds them (`EveryTermAndItsNegation…`).
- **Connection files**: no details (`RemoteFile.PhotoDetail` false, `SortTakenAt` null): terms match nothing, their
  negations everything; sorted by Date taken a connection search keeps the path order, as Rating.
- **Date taken sort** (`sort=taken`, search only, `SEARCH_SORTS`): two parts as Duration/Rating, dated files by
  `TakenAt` then path, then the rest by path in both directions; cursor `{TakenAt ticks}/{path}`, `/{path}` once
  undated. The search projection reads `TakenAt` (every search SQL changed by that column: baselines rewritten).
- Explanation (`search-photo.ts`): dates shown with `Intl` in UTC (a day on the camera's clock), "in" a year or month,
  "on" a day; two notes (where the details come from; an excluded one also finds files without them, not said for
  `gps:`).

## Shown in the properties (B1.5)

Code: `Files/PropertyReads/PhotoPropertyReads`, `PhotoProperties`, route in `Api/Endpoints/Browsing/PropertyEndpoints`;
client `files/properties/photo-details.component.*`, `photo-texts.ts`, `api.photoProperties`. Tests:
`PropertyRouteTests.APicturesDetailsAreReadFromTheFileOnDemand`, `PhotoPropertyReadsTests`, `properties.spec.ts`,
`photo-texts.spec.ts`. Docs: `docs/user-guide/browsing.md#photo-details` (screenshot `properties-photo.png`, scene
`properties`, which copies `tests/samples/photos/exif-gps-xmp.jpg` into the library for the shot), `managing-files.md`.

- `GET api/v1/files/properties/photo?path=`: right `library.browse` at the file (as the properties), rate limit
  `media`, 404 for a folder or a file not seen. Its own route, not a field of `GET files/properties`: the read takes
  up to 10 s, and the sheet shows at once; the section loads after ("Reading the details…").
- **The file wins**: `PhotoDetailsReader.Read` (16 MB / 10 s bounds, off the request thread); only when it gives null
  (can't be opened) the index row's columns, `fromFile: false` (no lens, exposure, title, keywords then). A file read
  but holding nothing gives all nulls with `fromFile: true` ("This file holds no date, camera or place."). Not a
  picture/video by extension: `PhotoProperties.None` without reading.
- `takenAt` is serialised without zone (`DateTimeKind.Unspecified` → `"2024-07-14T10:30:15"`); the client formats its
  parts in UTC (`Intl` with `timeZone: 'UTC'`) so the camera's clock is never moved to the browser's zone; offset as
  `UTC±hh:mm`.
- Place as coordinates `38.71400° N, 9.13933° W`, no map, no link ([fully-local](../development/fully-local.md)).
  Camera: the make dropped when the model starts with it ("Canon EOS 5D"). Exposure, aperture, focal length and ISO
  on one line.
- In the properties dialog's chunk (lazy listing dialogs): nothing added to the first download.

## Left for later

- Search results don't carry `TakenAt` (sorted by date taken, tiles still show the modification date).
- Connections: no details (syncs read no content); their properties show none.
- No setting turns the reading off (it doesn't depend on `Scan:ReadResolution`).
- HEIC sample (ffmpeg can't write HEIF) and RAW; Android's `©xyz` place and ffmpeg's `udta/meta` keys are not read
  by MetadataExtractor 2.9.3.

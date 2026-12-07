# HEIC and RAW pictures

Code: `src/Sfe.Core/Pictures/` (`PictureFormats`, `PictureDecoding`, `PictureSource`, `PictureTurns`, `ShownPictures`,
`ShownPictureRenderer`, `ShownPictureCache`; `Iso/` box reading; `Heif/` (`HeifReader`, `HeifMeta`, `HeifItems`,
`HeifLocation`, `HeifProperty`, `HevcConfig`, `HeifBitstream`); `Raw/` (`RawPreviews`, `TiffPreviews`, `Cr3Previews`,
`RafPreviews`, `JpegFrame`, `JpegOrientation`)), `ThumbnailService.RenderSourceAsync` / `GetShownPicturePath`,
`Ffmpeg.RunAsync(…, input, …)` (stdin), `MediaDimensions.ConvertedSize`, route `GET api/v1/pictures/{**path}`
(`LibraryEndpoints.ShownPictureAsync`); client `core/picture-formats.ts`, `Urls.picture`, `viewer-links.ts`,
`previews.service.ts`, RAW mark in `file-tile` and the viewer's title. Samples: `tests/samples/formats/`
(`agents/tools/samples/make-formats.mjs`). Tests: `Pictures/HeifReaderTests`, `RawPreviewTests`, `ShownPictureTests`,
`ShownPictureRouteTests`, client `picture-formats.spec.ts`, e2e `heic-raw.spec.ts`. Docs:
`docs/user-guide/picture-formats.md`. Epic steps B7.1–B7.2 (2026-12), built from ISO/IEC 23008-12 (HEIF),
14496-12 (ISOBMFF), 14496-15 (hvcC), TIFF 6.0, DNG 1.4 and the CR3/RAF layouts as publicly described; no libheif
(LGPL) nor any other project's code.

## Formats and defaults

- `PictureFormats`: HEIF `heic heif hif`, RAW `cr2 cr3 nef arw dng raf`, added to `FileTypeOptions.DefaultImages` and
  to the shipped `appsettings.json`. An install whose saved settings list `Images` keeps its list (docs say to add
  them). No migration: rows of these files get `Width`/`Height` at the next scans (null = read), details through the
  photo details task (`DetailsVersion` null).
- The client keeps the same lists (`core/picture-formats.ts`): converted pictures are never given to the browser as
  they are (Safari could show HEIC, not used: one path for all).

## HEIC: SFE extracts, ffmpeg decodes

- ffmpeg before 7.0 can't read HEIF at all and 7.0 not its grids (Ubuntu 24.04 has 6.1, Debian 12 5.1); the Docker
  image's 8.0.1 (Ubuntu 26.04, since H1) reads a single picture but takes only a grid's first tile, without `irot`.
  So `HeifReader` reads the `meta` box only (≤ 4 MB, through `BoundedReadStream`): `pitm`, `iinf` (infe v2/3),
  `iloc` (v0–2, methods 0 and 1), `iref` `dimg`, `iprp` (`ipco` + `ipma`), `idat`. Primary `hvc1` → one tile;
  `grid` → rows × columns tiles from its description (8 or 12 bytes, often in `idat`); other codecs (`av01`) → null,
  then the file goes to ffmpeg as is (7.1+ may read it).
- `HeifBitstream` writes an Annex B stream: each tile's `hvcC` parameter sets (repeated per tile: tiles configured
  differently still decode) then its NAL units with start codes. ffmpeg reads it on **stdin**
  (`-noautorotate -protocol_whitelist pipe -f hevc -i pipe:0`): ffmpeg never opens the file. Filters:
  `tile=CxR,crop=W:H:0:0` then `irot`/`imir` in ipma order (`PictureTurns`: irot 1 = `transpose=cclock`, imir axis 0
  = `hflip`). `clap` is ignored.
- Bounds: 4096 items, 1024 tiles, 256 MB of coded data, extents within the file; malformed boxes throw
  `FormatException` (caught: no picture).
- Checked against ffmpeg 2026's own HEIF reader on the grid sample (`TheGridLooksAsFfmpegsOwnHeifReaderShowsIt`,
  inconclusive on an ffmpeg that can't read grids).
- Checked 2026-12-06 in the SFE Docker image (Ubuntu 24.04, ffmpeg 6.1.1): `ffmpeg -i x.heic` fails ("moov atom not
  found"), SFE's stdin stream with the same filters gives RGB identical to ffmpeg 2026 on Windows; the RAW thumbnail
  path (`jpeg_pipe`) works there too. WSL's Ubuntu has no ffmpeg (no sudo): the HEIC tests are inconclusive there.
- Checked 2026-12-07 on Ubuntu 26.04's ffmpeg 8.0.1 (H1, `agents/tools/image-ffmpeg-tests/`): the HEIC and RAW tests
  pass; the comparison with ffmpeg's own reader is inconclusive (it gives the first 64×48 tile of the grid).

## RAW: the camera's JPEG preview

- `RawPreviews.Find`: TIFF-based (CR2, NEF, ARW, DNG) through MetadataExtractor's `TiffMetadataReader` (every
  `ExifDirectoryBase`: `0x201`/`0x202`, or one strip with compression 6/7); CR3: first sample of each `moov/trak`
  (`stsz` + `stco`/`co64`) and the orientation from `CMT1` in moov's `uuid` box (MetadataExtractor 2.9.3 doesn't read
  CR3); RAF: header offsets at 84/88, orientation from the JPEG's own EXIF. The largest **baseline/progressive** JPEG
  wins (`JpegFrame.IsPicture`): the lossless SOF3 sensor data of CR2/DNG is never chosen.
- Bounds: 16 MB / 10 s to find it, 64 MB for the preview, offsets checked against the file's length.
- Viewer picture: the preview bytes with their EXIF blocks taken out and one holding the RAW's orientation put first
  (`JpegOrientation.Apply`): no decoding, no ffmpeg. Thumbnails: the preview without EXIF on ffmpeg's stdin
  (`-f jpeg_pipe`) with the turn as filters (ffmpeg versions differ in following EXIF orientation).
- A RAW file without preview: no thumbnail (never handed to ffmpeg: its TIFF reader would show the tiny IFD0 one).

## The pictures shown (`ShownPictures`)

- `{CacheDirectory}/pictures/{ab}/{cd}/{key}.jpg`, the thumbnails' key; fresh while its time ≥ the file's (as
  thumbnails); empty = no picture (not tried again until the file changes); a missing ffmpeg caches nothing. One
  making per file at once (TaskCompletionSource, not cancelled by a request going away).
- HEIC: JPEG `-q:v 3`, at most 4096 px a side (`scale=…:force_original_aspect_ratio=decrease`), in a turn of the
  thumbnails' ffmpeg runs (`FfmpegLimits`), with their timeout.
- `ShownPictureCache`: 2 GB; past it the pictures made longest ago go, down to 90 %; measured once, then counted.
- They follow their file like thumbnails: `PreviewCacheMoves`, `DeletedPreviews`, `RelinkPreviews`,
  `LibraryCopies` use `ThumbnailService.GetShownPicturePath`.
- Route `GET api/v1/pictures/{**path}`: `files.view` at the file (`FolderScoped`), rate limit `media`, `no-store`,
  404 for other files or no picture. Connections have none: the client uses their thumbnail (`Urls.picture`).

## Client

- Listing: converted pictures use their thumbnail (the original only in the one-per-row view with
  `singleViewOriginals`: then the server's picture). Viewer: always progressive (thumbnail, then the picture).
- The picture editor isn't offered for them (`opening-commands.ts`, viewer `editable`).
- RAW mark: a `.badge` on tiles (no new CSS), `<b class="raw-mark">` in the viewer's title line.

## Samples (`tests/samples/formats/`)

- `make-formats.mjs` writes the HEIF and DNG containers from the specs; the HEVC pictures come from
  `media.json` (`heic-still-64x48.hevc`, `heic-tiles-64x48.hevc`: libx265, `keyint=1`, one thread, byte-identical
  runs). x265 signals all-intra streams as Main Intra (an RExt profile), unlike phones (Main / Main Still Picture):
  ffmpeg decodes both. `grid-rotated.heic`: 2×2 tiles of 64×48 cropped to 120×90, `irot` 1 (shown 90×120);
  `still.heic`: one picture with an Exif item; `preview.dng`: IFD0 thumbnail, SubIFDs raw CFA + 160×120 JPEG
  preview, orientation 6. Other RAW layouts are written by the tests (`Pictures/RawFiles.cs`).
- ffmpeg can't write HEIF, and no tool on the machine could (no libheif): hence the generator.

## Pairs

- A RAW file beside its JPEG/HEIC, and a Live Photo, are shown as one tile on the client:
  [picture-stacks](picture-stacks.md).

## Left for later

- HEIC files of connections are given to ffmpeg as they are (no conversion route on connections).
- AVIF stays with ffmpeg's own reader; HEIC with alpha (`auxl`), `clap` and HDR gain maps are ignored.

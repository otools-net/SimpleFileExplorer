# 6. Pictures and file formats

Research items B7 and B5 ([research](../feature-research-2026-12.md)). Seen in Immich, PhotoPrism, digiKam
(AGPL/GPL: clean room), Czkawka (MIT core: may be read for the hash idea, not its GPL GUIs)
([clean-room](../clean-room.md)). Every step also follows the list in the [README](README.md).

## B7. HEIC, RAW, PSD, office, 3D — S to M each

- [x] **B7.1 HEIC/HEIF.** Thumbnails and viewing through ffmpeg (already used; no libheif, LGPL); serve a converted
  JPEG/WebP to browsers that can't show HEIC, cached like thumbnails; dimensions in the index. Sample in
  `tests/samples/`.
- [x] **B7.2 RAW** (CR2/CR3/NEF/ARW/DNG/RAF): the embedded full-size JPEG preview (offsets read by MetadataExtractor,
  so after B1.1) as thumbnail and viewer picture, with a "RAW" mark.

B7.1–B7.2 done 2026-12-06 ([heic-and-raw](../../features/heic-and-raw.md); `310ca20b`…`0cf1d7b6`, no migration, no
new dependency): the Docker image's ffmpeg 6.1 can't open HEIF (grids need 7.1+), so SFE reads the HEIF `meta` box
itself (`Core/Pictures/Heif/`, from ISO/IEC 23008-12 / 14496-12/-15) and pipes the HEVC tiles to ffmpeg (`-f hevc
-i pipe:0`, `-protocol_whitelist pipe`; tile + crop + irot/imir); non-HEVC HEIC goes to ffmpeg as is. RAW: the
largest baseline JPEG preview (TIFF IFDs; CR3 tracks and RAF header read directly), turned by an EXIF block. `GET
api/v1/pictures/{**path}` (`files.view`, `media` limit) from `{cache}/pictures` (2 GB cap, follows moves), HEIC
capped 4096 px, Safari too; nine extensions added to the defaults (installs with their own list: docs say add them);
samples from `agents/tools/samples/make-formats.mjs`. Left: screenshot, connections' HEIC, AVIF/alpha/HDR, real
camera files untested.
- [x] **B7.3 Pairs and stacks.** `IMG_1.CR2` + `IMG_1.JPG`, bursts, Live Photos (`.HEIC` + `.MOV`) shown as one tile
  with a stack badge, grouped at listing time by name pattern on the page (setting per user); hover plays the motion
  part. Decide what a selection/delete of a stack does (all parts: say so).
  Done 2026-12-07 ([picture-stacks](../../features/picture-stacks.md); `f02d8a1f`, no migration, no dependency):
  grouped on the client by name over the loaded files (same folder, any case): RAW + cover picture, Live Photo
  (cover + `.mov` not known to last over 10 s), bursts `_BURST<digits>` (iPhone/Samsung bursts have no name pattern:
  left out); a pair split by a page joins in place when the next page comes; files being written never stack; every
  action (select, move, copy, download as zip, share, tags, rename, delete, drag, keys) acts on **all files** and
  says so (badge, menu hints, delete dialog's names); quick links, properties and details panel use the cover;
  search results group, the timeline and "search everywhere" don't; per-browser switch `sfe.stacks` ("Group pairs
  and bursts"); viewer steps over a stack once with buttons per file; Live Photo motion on hover through the
  animated-hover setting. +8 kB first download.
- [x] **B7.4 Office previews.** DOCX/XLSX/PPTX/ODT: thumbnails from `docProps/thumbnail.jpeg` (zip reading exists);
  client preview with docx-preview (Apache-2.0) and SheetJS CE (Apache-2.0; take it from its own registry,
  check the licence of that build), lazy chunks.
  Done 2026-12-07 **except the spreadsheet viewer** ([office-previews](../../features/office-previews.md);
  `e3c14174`, docx-preview 0.4.1 Apache-2.0, its jszip taken under MIT): server thumbnails for docx/docm/xlsx/xlsm/
  pptx/pptm/odt/ods/odp through SFE's zip reader (JPEG/PNG only, ≤ 10 000 entries looked at, ≤ 4 MB held to its
  declared size, DTDs refused; none for connections); Word documents in the viewer (lazy 76 kB chunk, pictures as
  `data:`, no fonts or embedded HTML, sanitised, CSP; ≤ 50 MB); others show their thumbnail and Download;
  `schemas.openxmlformats.org`/`schemas.microsoft.com` allowed in `WebClientHasNoExternalResources` (XML
  identifiers, never fetched). **Left: SheetJS CE** for XLSX/ODS — this machine's npm has `allow-remote=none`, which
  refuses SheetJS's CDN tarball (owner: allow it or vendor the build).
- [x] **B7.4b Spreadsheets in the viewer** (owner, 2026-12-07: vendor SheetJS CE). Put a pinned SheetJS CE build
  (Apache-2.0, from SheetJS's own distribution, with its `LICENSE` and version noted) in the repository (e.g.
  `src/Sfe.Web/vendor/sheetjs/`), referenced by a local path in `package.json` so `npm ci` stays offline; XLSX/ODS
  read in a lazy chunk, sanitised like Word documents, bounded (sheets, rows, cells shown); how to update it
  written in [office-previews](../../features/office-previews.md).
  Done 2026-12-07 (`5943cb4f`, fix `da648406`): SheetJS CE 0.20.3 (Apache-2.0) vendored as the release tarball
  `src/Sfe.Web/vendor/sheetjs/xlsx-0.20.3.tgz` (a folder link left it out of `3rdpartylicenses.txt`), `npm ci`
  offline, the Dockerfile copies `vendor/` first; `xlsx xlsm xlsb xls ods` as sheet tabs of cached values (no
  formulas, no HTML from the file, links only http(s)/mailto), ≤ 50 sheets, 1000 rows, 100 columns, 50 000 cells,
  20 MB; lazy chunk 500 kB / 135 kB gzip. Word and spreadsheet views own the wheel (it jumped to the next file).
  Left: `.fods`, merged cells and styles, codepage tables for old XLS, a web worker.
- [x] **B7.5 3D models** (glTF/GLB/STL/OBJ): three.js (MIT) viewer in a lazy chunk.
  Done 2026-12-07 (`67217d50`, [model-viewer](../../features/model-viewer.md)): three.js 0.187.0 (MIT) in a lazy
  chunk (664 kB / 137 kB gzip); orbit, framing, Reset; a `.gltf`'s files only from its own folder through SFE's file
  route (no scheme, no `..`; 64 MB model, 128 MB of files, 256 files); three.js's GLTFParser loaders replaced because
  the CSP refuses `fetch(blob:/data:)` (internal fields: re-check on updates). No thumbnails, Draco, meshopt, KTX2,
  `.mtl` or animations. First download 962.2 kB.
- [x] **B7.6 PSD/AI/EPS** embedded preview; **SVG** thumbnails rasterised on the server safely (no scripts, no
  external refs).
  Done 2026-12-07 ([design-files](../../features/design-files.md); `0488e46a`, refactor `807ef286`; no migration,
  no dependency): PSD/PSB composite drawn by SFE as raw pixels for ffmpeg (8/16-bit RGB, gray, indexed, CMYK; sampled
  to 4096 px reading only the rows needed), else resource 1036; AI: XMP thumbnail; EPS: DOS-header TIFF,
  `%BeginPhotoshop`, XMP (PostScript never run); viewer picture through `pictures` (`DesignViewComponent`). SVG:
  thumbnails only, by ffmpeg's librsvg from a copy cleaned by `SvgCleaner` (scripts, foreign content, external
  href/url()/@import/xml:base, DTD entities removed; 8 MB, 50 000 elements, 5 000 `use`), only when ffmpeg has
  librsvg (Docker yes, Windows gyan no). Trap: `-frame_size` for `tiff_pipe`/`svg_pipe` on stdin. Left: EPSI/WMF,
  Lab/32-bit, colour profiles, SVG in the viewer, `.ai` in the PDF viewer, connections.
- [x] **B7.7 Audio waveform/spectrogram thumbnail** through ffmpeg (cover art is the media-tools plan's A.4).
  Done 2026-12-07 ([audio-thumbnails](../../features/audio-thumbnails.md); `d6de8a6e`): the cover first
  (`-map 0:v:0`), else a square waveform (`showwavespic`); the tile is square before load (a wide waveform re-packed
  rows and detached open menus); a timeout is cached as none. Server part of media-tools A.4. Left: the cover in the
  players and Media Session, a spectrogram. First download 963.6 kB before E13.

## B5. Similar pictures (perceptual hash) — M

- [x] **B5.1 Hash.** 64-bit dHash (or pHash) from the thumbnail SFE already makes (no extra decode), stored on the
  index (migration + backfill task). Tests on committed near-duplicates (resized, re-encoded, cropped).
- [x] **B5.2 Matching.** Hamming distance through a BK-tree or multi-index buckets (never all-pairs), threshold
  setting; groups as the similar-videos finder makes them.
- [x] **B5.3 UI.** Reuse the similar-videos page and the duplicate remover; docs with screenshots.

B5 done 2026-12-06 ([similar-pictures](../../features/similar-pictures.md); `3b6ce112`…`76d00c88`, index migration
`PictureHashes`, no new dependency): dHash (same 9×8 code as video fingerprints, moved to `Pictures/DifferenceHash`;
re-encoded 0–2 bits, half size 4, 3 % crop 4, other pictures 32–40) of the **thumbnail** (made and kept when missing:
20–40 KB per picture on upgrade), one ffmpeg run per batch; "Picture fingerprints" task 2 min after start and after
each scan (`ScanCoordinator.Ended`), not inside scans; flat pictures (contrast < 16) get no hash; exact multi-index
matching, 4 × 16-bit bands ± 2 bits, union-find; `FileTracking:SimilarPictures:MinimumPercent` 90 (lowest 84);
buckets over 4 096 passed, at most 8.4 M pictures; right `tracking.similar` reused ("videos and pictures"),
removal `tracking.duplicatesRemove` only for pairs grouped by the last comparison; sibling page
`admin?section=tracking&page=pictures`; finder base `SimilarComparison` shared with videos. Left: sentences for the
two tasks in `notifications/task-notices.ts` (skipped for first-download room, now available), rotated/mirrored
copies, connections.

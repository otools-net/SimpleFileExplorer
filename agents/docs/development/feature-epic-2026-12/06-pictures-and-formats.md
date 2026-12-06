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
- [ ] **B7.3 Pairs and stacks.** `IMG_1.CR2` + `IMG_1.JPG`, bursts, Live Photos (`.HEIC` + `.MOV`) shown as one tile
  with a stack badge, grouped at listing time by name pattern on the page (setting per user); hover plays the motion
  part. Decide what a selection/delete of a stack does (all parts: say so).
- [ ] **B7.4 Office previews.** DOCX/XLSX/PPTX/ODT: thumbnails from `docProps/thumbnail.jpeg` (zip reading exists);
  client preview with docx-preview (Apache-2.0) and SheetJS CE (Apache-2.0; take it from its own registry,
  check the licence of that build), lazy chunks.
- [ ] **B7.5 3D models** (glTF/GLB/STL/OBJ): three.js (MIT) viewer in a lazy chunk.
- [ ] **B7.6 PSD/AI/EPS** embedded preview; **SVG** thumbnails rasterised on the server safely (no scripts, no
  external refs).
- [ ] **B7.7 Audio waveform/spectrogram thumbnail** through ffmpeg (cover art is the media-tools plan's A.4).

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

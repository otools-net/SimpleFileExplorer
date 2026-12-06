# Similar pictures (perceptual hash)

Code: `src/Sfe.Core/Indexing/PictureHashes/` (`PictureHash`, `PictureHashReader`, `PictureHashBackfill`,
`PictureHashTask`), `Pictures/DifferenceHash`, `FileTracking/` (`PictureMatcher`, `SimilarPictureFinder`,
`SimilarComparison` shared with the videos, `DuplicateRemover.RemoveSimilarAsync`), `Data/PictureHashModel`, migration
`PictureHashes` (SQL Server and PostgreSQL), `Sfe.Api/PictureHashWorker.cs`, `Endpoints/Scanning/SimilarPictureEndpoints`,
`Tasks/BackgroundTasks.Media.cs`; client `tracking/` (`similar-listing.ts` shared with the videos' panel,
`similar-pictures-panel`, `similar-picture-group`, `similar-picture-api.ts`, `similar-picture-texts.ts`). Samples:
`tests/samples/media/mandelbrot-*.jpg`, `testsrc2-640x480.jpg`, `grey-64x48.jpg` (`media.json`). Tests:
`PictureMatcherTests`, `SimilarPictureTests` (ffmpeg), client `similar-pictures.spec.ts`, e2e
`similar-pictures.spec.ts`. Docs: `docs/administration/duplicates-and-moves.md#similar-pictures`,
`background-tasks.md`, `upgrading.md`. Epic step B5 (2026-12), built from the published descriptions of dHash; no code
of Immich, PhotoPrism, digiKam or Czkawka read.

## The hash

- **dHash, not pHash** (decided 2026-12-06): 64 bits from 9×8 grey pixels (`DifferenceHash`, the same code as the
  video fingerprints'), no DCT, integers only. pHash is steadier under contrast/gamma changes, which copies seldom
  have. Measured on the samples with 480-px thumbnails: re-encoded 0–2 bits, resized to half 4, 3 % cut from each
  side 4, another picture ~32–40.
- **From the thumbnail**, never the original: `ThumbnailService.GetAsync` (making it when missing, cached as a listing
  would: disk grows by a thumbnail per picture, said in `docs/upgrading.md`), then `PictureHashReader` pipes a whole
  batch of thumbnails into **one ffmpeg run** (`-f image2pipe -c:v mjpeg -i pipe:0 -vf scale=9:8:flags=area,format=gray
  -f rawvideo`): 72 bytes per JPEG, the filter follows each size. Fewer bytes than JPEGs (a damaged one is skipped)
  → the batch is halved and read again, down to single files. Runs in a turn of the thumbnails' ffmpeg gate.
- Flat pictures (9×8 contrast < 16) get no hash. Stored as `Files.PictureHash` (`bigint`, the bits as `long`) and
  `PictureHashVersion` (`PictureHash.Version`, null = due). Hashed with nothing (no thumbnail possible, excluded
  folder, flat, other root) = version set, hash null: not tried again until the file changes or the version rises.
  A file gone stays due (the next scan removes the row).
- A scan that sees a changed file (and `RefreshFileAsync`, the picture editor's saves) sets both columns null
  (`PictureHashBackfill.MarkWritten`: attached entries need the columns marked).

## The task "Picture fingerprints" (`BackgroundTaskKind.PictureHashes`)

- As photo details' task: `IX_Files_Extension_PictureHashVersion_Id`, one image extension and one due version at a
  time, 50 by id, one thumbnail at a time (at most one of the thumbnail gate's slots), one write per batch; resumable.
- Runs by itself (`PictureHashWorker`, per space): 2 minutes after the space starts, then after each scan
  (`ScanCoordinator.Ended`), when any picture is due and thumbnails are available (`backfill.CanHash`). Thumbnails
  turned off during a run fail it ("what is left stays due").
- Rights: the task system's.

## Matching (`PictureMatcher`)

- Multi-index hashing, exact: 4 bands of 16 bits; two hashes ≤ d apart have a band within ⌊d/4⌋ bits. Per band, a
  counting sort (65,536 buckets) and each bucket compared with itself and the buckets within the band radius (1, 17 or
  137). Union-find over the links: groups as the similar videos' (a picture joins when it matches any member).
- `MinimumPercent` (setting `FileTracking:SimilarPictures:MinimumPercent`, default 90, lowest 84): similarity =
  (64 − d) × 100 / 64; 90 % = 6 bits, 84 % = 10 bits (radius 2). Lower would need radius 3 (697 buckets per bucket).
- Bounds: buckets over 4,096 pictures are passed (their square would cost; such band values are shared by unrelated
  pictures). At most 8,388,608 pictures read (`MaxPictures`, logged beyond). Memory: id + hash + 2 ints per picture,
  read from `IX_Files_PictureHash_Id` alone; only the grouped pictures are then read with paths (1,000 ids a query).
  100,000 random hashes at 10 bits: ~1 s (`PictureMatcherTests`).
- Reference: most pixels (`Width × Height`), then the biggest file, then the path; members by match then path.

## Comparison and pages

- `SimilarPictureFinder : SimilarComparison` (the base holds the run state, history, snapshot, cursor `{run}:{start}`,
  folder filter, folder rules and row loading, shared with `SimilarVideoFinder`). Results in memory only. The status
  record is `SimilarVideoStatus` for both (OpenAPI schema name kept).
- `GET api/v1/similar-pictures` (`tracking.similar`, folder-scoped), `POST api/v1/similar-pictures` (start),
  `POST api/v1/similar-pictures/remove` (`tracking.duplicatesRemove` at the picture removed, `Duplicates:AllowRemove`):
  refused unless the last comparison put both in one group (`AreGrouped`, a path → group map built at publish), then
  `DuplicateRemover.RemoveSimilarAsync`: same as duplicates (tags, favourites, rating, trash, same-file refusal)
  without the byte comparison.
- Rights: `tracking.similar` reused ("Find similar videos and pictures").

## Client

- Page `admin?section=tracking&page=pictures`, a sibling of the videos' page; the panels share `SimilarListing`
  (load, poll, Compare now, folder-only per browser `sfe.similarPictures.folderOnly`). Routes in
  `SimilarPictureApi` (not `Api`), so that they load with the admin chunk.
- Task names and purposes added to `tasks.ts` (first download). `task-notices.ts` was left alone (its "other"
  sentences serve the two new tasks) to keep the first download under its warning; add `pictureHashes` and
  `similarPictures` there once there is room.

## Left for later

- Rotated or mirrored copies (hash the 8 orientations), connections' pictures (no index rows with hashes), a
  "Similar" action in a picture's menu, transient ffmpeg failures (timeouts) count as "no hash" until the file changes.

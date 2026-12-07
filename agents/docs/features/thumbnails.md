# Thumbnails and previews

Code: `src/Sfe.Core/Thumbnails/` (`ThumbnailService` (disk cache, concurrency gate), `Ffmpeg` (locate + run)),
`Core/Upgrades/Steps/V1_40_0/ShardCacheLayout`; client `PreviewsService`, `PreviewImageDirective`,
`ConfigService.isLargeImage`, `FileTileComponent`.

- Cache layout: `{k[0..2]}/{k[2..4]}/{k[4..]}.bin`, `k` = `ThumbnailService.CacheKey` = lower hex SHA1 of
  `{SHA1(folder)}/{SHA1(file)}` (the pre-1.40 folder/file names, so the update renames without the sources); empty
  file = no thumbnail. Trickplay uses the same key ([trickplay.md](trickplay.md)).
- What gets one: `ThumbnailRenderer.HasThumbnail` (pictures, videos, audio files
  ([audio-thumbnails](audio-thumbnails.md)), office documents ([office-previews](office-previews.md)), design files
  ([design-files](design-files.md)), comic books, by their first page ([comic-reader](comic-reader.md))). The ffmpeg runs are
  `ThumbnailRenderer`'s; the cache and the jobs are `ThumbnailService`'s.
- `Thumbnails:ExcludedFolders`: cached ones served, none made ([folder-exclusions.md](folder-exclusions.md)).
- Unwanted thumbnail jobs are dropped before ffmpeg ([scale.md](../development/scale.md)).
- Images/thumbnails are sent `no-store`; trickplay sheets are cacheable (URL carries its `version`).
- `ConfigService.isLargeImage` (size > `config.largeImageSize`, thumbnails on) picks thumbnail-only vs original in
  listings and the viewer.
- `Thumbnails:SingleViewOriginals` (`/api/config` `singleViewOriginals`) makes `FileTileComponent` ask
  `PreviewsService.sources(item, true)` in the `single` view.
- Tile shapes (justified grid, `--ratio`, `--ratio-guess` in `files/grid.css`): `PreviewsService.shapeOf(item)` = the shape
  learned from an earlier render, else the index's `width`/`height` (oriented as shown); the loaded preview's wins.
  The guess (row height) counts both. Before, tiles took their shape only on load and rows re-packed under the finger
  (e2e `listing.spec.ts`, "does not move once shown"). Captions (`.tile .info`) are not `content-visibility: auto`
  (their 54–124 px height came late and moved the rows); only previews are. Measured cheaper without it
  (`specs/diagnose/listing-cost.spec.ts`: layout 450–530 against 560–820 ms listing 600 photos at 4× CPU).
- Cancelling thumbnails: `ThumbnailService.CancelAll` ([background-tasks.md](background-tasks.md)).
- A cache layout change needs an upgrade path ([production-upgrades.md](../development/production-upgrades.md)).

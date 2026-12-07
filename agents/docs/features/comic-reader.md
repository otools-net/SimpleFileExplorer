# Comic reader (CBZ, CB7, CBR, CBT, folders of pictures)

Code: server `src/Sfe.Core/Pictures/Comics/` (`ComicFormats`, `ComicPageOrder`, `ComicCovers`),
`ArchiveCatalog.Pictures.cs` (`FilesNamed`), `Api/Endpoints/ArchiveFiles/ExploreEndpoints.Comics.cs` (routes),
`ExploreEndpoints.Openings.cs` (`EntryOpening.Rights`), `ComicPage`/`ComicPages` in `ExploreContracts.cs`,
`PictureDecoding.Open`, `ThumbnailRenderer.HasThumbnail`, `PlaybackRules.IsDocument`; client `app/formats/comic/`
(`comic-files.ts` (initial bundle), `comic-view.component.*`, `comic-pages.ts` (`ComicPageSource`),
`comic-layout.ts` (pure), `comic-gestures.ts`, `comic-settings.ts`, `comic-texts.ts`), `COMIC_FORMAT` and
`formatOf(…, { asComic })` in `formats/formats.ts`, `readAsComic` in `files/commands/opening-commands.ts`,
`asComic=1` in `view-page.component.ts`, `readDocument` (`'comic'`) in `library/marks/read-documents.ts`,
`PreviewsService` (`hasPictureInside`). Samples: `tests/samples/archives/comic.cbz`, `comic.cb7` (by
`agents/tools/samples/make-archives.mjs`), CBR = SharpCompress' `Rar5.rar` copied. Tests: `ComicCoverTests`,
`ComicThumbnailRenderTests` (ffmpeg), `ExploreRouteTests.Comics.cs`, `ReadingProgressTests` (comic row), client
`comic-layout.spec.ts`, `comic-view.component.spec.ts`, rows in `formats.spec.ts`, `files.spec.ts`,
`previews.service.spec.ts`; e2e `comics.spec.ts`; docs scene `comics` (`viewer-comic.png`). User docs:
`docs/user-guide/viewer.md#comic-books`. Epic step C4.1 (2026-12), built from behaviour only (no other reader's code,
no new dependency).

## Server

- `ComicFormats.IsComic`: `cbz cb7 cbr cbt` (classified `File`: no setting, no index change, no migration);
  `IsPage`: `jpg jpeg png gif webp avif bmp` by name (what browsers show). The format comes from the bytes
  (`ArchiveFormats.Detect`), as for exploring: a CBR that is a zip reads as a zip.
- **Reading order** (`ComicPageOrder`): paths compared segment by segment with `NaturalComparer` (numbers by value,
  case aside), a shorter path first on a tie, then ordinal. So `Chapter 2/…` before `Chapter 10/…`, `Page 2` before
  `Page 10`. The client sorts nothing for archives.
- `GET api/files/comic/pages?path=` (`files.view`, `RequestLimits.Media`): `OpenCatalogAsync` as `GET explore`
  (202 `{ read }` while the catalog is built, the per-caller read limit, 409/422 as there), then
  `ArchiveCatalog.FilesNamed(IsPage, MaxComicPages 10 000, MaxComicScanned 100 000)`: one query on the primary key
  (`Kind = 0 ORDER BY Id LIMIT scanned + 1`), the folder paths looked up once per folder (a loop, cached). Encrypted
  pictures are left out and counted (`encrypted`); `complete` false when a bound cut the list or the catalog stopped;
  `needsPassword` for an encrypted list (no unlock is taken here: such comics are read through **Open as archive**).
- `GET api/files/comic/page/{archive}/{id}/{name}` (`files.view` only, `RequestLimits.Media`, `NeverRunByPages`):
  `OpenEntryAsync` with `EntryOpening.Rights = [files.view]` (the archive viewer's entry routes keep
  `files.view` + `files.download`, `EntryRights`); 404 unless `name` is a page by name and the entry's own name;
  always inline (`Serve(…, download: false)`), `MaxPreviewMegabytes`, a stored zip entry as a seekable slice, the same
  hostile-ratio, password and skip checks, `private, no-cache` + ETag.
- **Decision (2026-12-07):** reading a comic is viewing it, as a book's pages (`files/epub/…`, `files.view`) and a
  library picture (`files/raw`, `files.view`) are; only pictures are served by this route, never as a download.
- **Cover** (`ComicCovers.Find`, through `PictureDecoding.Open`): the first `MaxEntries` (10 000) entries read by
  `ArchiveReader.ReadEntries` (streamed: only the smallest page in reading order is kept), that page read whole if
  ≤ 32 MB and not encrypted, at most 256 MB of the entries before it unpacked (`EntryLimits`, solid 7z/rar), held to
  its declared size; the format from its first bytes (`jpeg_pipe`, `png_pipe`, `gif_pipe`, `webp_pipe`,
  `bmp_pipe`, all with `-frame_size <bytes>`); anything else, an `ArchiveException`, no page: no thumbnail (cached
  empty). Comics had no thumbnail before (`HasThumbnail` false): no cache entry to drop, no cache bump.
- Progress: `PlaybackRules.IsDocument` includes comics, so their rows follow the documents' rules (read only at the
  last page or `ended`, no fallback to `Files.Duration`); `Position` = page, `Duration` = pages, `Place` null.

## Client

- `COMIC_FORMAT` (priority 20, `page: true`) matches `isComic`: a comic extension and `exploresArchives()` (the
  config's `archives`, i.e. `files.view`). Not on connections (`PLACE_FORMATS`). Comics stay containers: **Open as
  archive** still explores them.
- **Folders**: `formatOf(folder, { asComic: true })` is the only way a directory gets a format (`isViewable` stays
  false). Item menu **Read as a comic** (`readAsComic`, in the "Open as" group, flat when alone; folders only, refused
  without `files.view`) navigates to `/view?path=<folder>&asComic=1` (the view page: not the viewer, which sits at its
  400-line limit). `ComicPageSource` pages `api.browse` (sort `name`: the listing's natural order; 500 asked, the
  server's own most taken: the next offset is `offset + items.length`), keeps `kind === 'image'` minus HEIC/RAW
  (`isConvertedPicture`: the browser can't show them), shows the first ones at once and goes on to 10 000.
  Pictures come from `FILE_SOURCE.original` (`files/raw`). No account progress for folders (no `Files` row): the
  browser's own page only (`sfe.comic.pages`).
- Layouts (`comic-layout.ts`): `single`, `double` (cover alone, then pairs; a page wider than 1.1 × its height stands
  alone, and so does the page before it: `comicViews`), `scroll` (all pages, `loading="lazy"`, `aspect-ratio` from the
  measured shape else `2 / 3`; the page read is the one under the stage's top, by `elementFromPoint`, the last when
  scrolled to the end). Fits: `width`, `height` (default), `original`; the stage scrolls when larger. Right to left:
  `:host(.right-to-left)` reverses a pair (`row-reverse`), and ← / left taps / left swipes go forward.
- Settings per browser (`sfe.comic.mode`, `sfe.comic.fit`, `sfe.comic.rtl`), as the reading preferences; the
  direction is global, not per comic.
- Prefetch: the next three pages after the view and the one before (`pagesToPrefetch`) as `Image` objects, at most 8
  kept; their loads also give the pages' shapes (spreads found before they are shown).
- Gestures (`ComicGestures`): ← →, Home/End, Space/Page Down/Page Up scroll the stage first then turn (Space on a
  focused button presses it), clicks/taps on the outer thirds, swipes ≥ 50 px and 1.5 × more sideways than down (none
  while the page scrolls sideways), the wheel once the stage can't scroll further (one turn per 350 ms). The host has
  `data-owns-keys` (the viewer leaves keys, wheel and swipes to it); the stage is focused once the pages are listed.
- Progress (`ReadingProgress`): opens at the account's page (else this browser's), reports the **last page shown**
  (a pair's second page), `start: 2`, `reachedEnd` when the last page shows (not while a folder is still listed).
  `readDocument` says `'comic'` (Continue card "Page x of y", Mark as read/unread, `read:`).
- `PreviewsService` asks the server's thumbnail for comic extensions (library only).

## Measured / bounds

- First download +0.6 kB (971.2 → 971.8 kB): the format's entry, `comic-files.ts`, the menu command; the reader is
  a lazy chunk.
- A comic of thousands of pages: one list request (≤ 10 000 pages, ≤ 100 000 entries looked at), pages fetched one at
  a time as shown plus 4 ahead; the scroll layout draws every page's `<img>` lazily (10 000 elements at most).

## Left for later

- Unlocking a comic whose list or pictures are encrypted (today: **Open as archive**).
- Comics of connections and public shares; folders read as comics in the viewer itself.
- Reading direction per comic (ComicInfo.xml `Manga`), double-page offset toggle, zoom by pinch beyond the browser's.
- The account's progress for folders read as comics.

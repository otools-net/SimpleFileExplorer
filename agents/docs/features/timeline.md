# Timeline and On this day

Code: server `Core/Timeline/` (`TimelineService`, `TimelineCounts`, `TimelineModels`), `Api/Endpoints/Browsing/
TimelineEndpoints`, `FileSearchService.PicturesAndVideos` / `ItemsAsync`, `SearchAsk.PicturesAndVideos`,
`FileEntry.TakenMonthDay` (`ModelDialect.TakenMonthDaySql`, `PhotoDetailsModel`), migration `OnThisDay`; client
`library/timeline/` (`TimelineComponent`, `timeline-layout.ts`, `timeline-run.ts`, `timeline-cells.ts`,
`TimelineLoader`, `TimelineScrubberComponent`, `timeline-key-bindings.ts`, `timeline-texts.ts`),
`library/listing-timeline.ts` (`ListingTimeline`), `listing-view.ts`, `dashboard/widgets/on-this-day-widget.component.ts`,
styles `timeline.css`, `on-this-day.css` (lazy, the components' `styleUrl`). Tests: `SearchCombinationTests.Timeline`,
`PhotoDetailsScanTests` (SQLite upgrade), `timeline-layout.spec.ts`, `listing-timeline.spec.ts`,
`on-this-day-widget.spec.ts`, e2e `timeline.spec.ts`. Docs: `docs/user-guide/browsing.md#timeline`, `#dashboard`,
`keyboard.md`. Epic steps B2.1, B2.2, B4.1 (2026-12), built from behaviour only (Google Photos, Immich: no code read).

## Server

- `GET api/v1/timeline?path=&q=` (`library.browse`, folder-scoped, rate limit `search`): the pictures and videos of
  the scope (the search's `Matches`: query, folder tree, hidden tags, folder rules, `fav:` account) counted per
  year/month of `TakenAt`, newest first, and the undated count. Each month carries `after`: the cursor of
  `GET search?sort=taken&desc=true&picturesAndVideos=true` that starts at it, `{ticks of the month's last instant}/`
  with the library's top as the path (every path is after it, so a file at that very tick isn't passed);
  `undatedAfter` is `/` (the second part of the sort). The client never builds cursors.
- `picturesAndVideos=true` on `GET search` (`SearchAsk.PicturesAndVideos`): the matches whose extension is an image or
  video of the settings (`type:image`/`type:video`'s lists), applied after the folder rules. Not a query term: a
  term appended to the query would join only its last `,` group.
- **Cached** (`TimelineCounts`, one per space, like `TagFileCounts`): 60 s, at most 64 entries (cleared when full),
  dropped when `LibraryBrowser.Changes` moves (any folder SFE changed). Scans, the photo details task and tags changed
  show within the minute. Counting reads every picture of the scope (a GROUP BY on `TakenAt`'s year and month, which EF
  translates on the three providers): the cache is what keeps it off each request ([scale](../development/scale.md)).
- Search results and listed files carry `takenAt` (`LibraryItem.TakenAt`, no zone: `ItemIndexData.MarkFilesAsync`,
  `FileSearchService.ToItem`).

## On this day (B4.1)

- `Files.TakenMonthDay` = month × 100 + day of `TakenAt`, a **computed column** (as `Pixels`): SQL Server virtual
  (`MONTH()*100+DAY()`), PostgreSQL stored (`date_part`, immutable on `timestamp`; adding it rewrites `Files` once),
  SQLite virtual (`substr` of the date text: no date function needed), added to an existing SQLite index at start by
  `DatabaseSchema` with its index. Computed rather than written by scans and the photo details task: it fills itself
  for the rows already read and can't drift. Index `IX_Files_TakenMonthDay_TakenAt`.
- `GET api/v1/timeline/on-this-day?date=yyyy-MM-dd` (the client sends its own today; the server's when left out):
  years before `date`'s year with files of that month and day (28 Feb of a common year takes 29 Feb too), newest first,
  at most 30 years (`MaxYears`), each with its count and its first 24 (`MaxPerYear`) in the order taken. One GROUP BY
  on the index range, then one capped query per year. Cached as the counts. Items filtered by `state.Seen`, with the
  account's favourites.
- Dashboard card `onThisDay` (`library.browse`, in `DEFAULT_LAYOUT` at the top of the second column): 6 square previews
  per year (`PreviewsService.sources`, made once per item: a new array at each check would restart the preview's
  sources), a picture revealing its file, the count opening `taken:<year>-<MM>-<dd>` sorted by date taken.

## The timeline view (B2.2)

- A **view of the listing page** (`View` = `timeline`, the per-browser `sfe.view` beside grid/list/single), not a page
  of its own: selection, menus, the viewer, the slideshow and the dialogs are the listing's. `ListingStore.timeline`
  (not for a connection, nor a search everywhere) makes the pages a search of the route's `path`/`q` with
  `sort=taken`, newest first, `picturesAndVideos` (`ListingPages.fetchAfter`, search page size); `sort()` is
  `taken`, so tiles show the date taken. Switching in or out of it loads again. `@defer (on immediate)` in the page:
  the timeline, its CSS and texts are a chunk of their own (+3.9 kB in the first download for the store, view and
  viewer hooks).
- **The run**: the store's items are one contiguous run of that sort, starting at the newest or at a month's cursor
  (`ListingTimeline.loadFrom`, a new `generation`), grown forwards by `loadMore` and backwards by `prepend` (pages read
  from an earlier month's cursor until the run's first file, `TimelineLoader.loadBefore`). So the viewer, the
  slideshow and the selection read an ordinary listing; `ViewerSteps` steps back past the run's start through
  `ListingTimeline.earlier` (the previous button stays enabled while it is set).
- **Layout** (`timeline-layout.ts`): month sections from the counts before anything loads: a 48 px heading, then
  rows of square cells (`timelineColumns`: ~190 px, ~110 px on a phone, at least 3). A section read to its end takes
  its loaded count (`loadedCounts`): a stale count changes that section's height only. Only the headings and cells
  of the screen and one screen around it are drawn (`cellsBetween`, absolute positions); the screen is measured in
  whole cells so scrolling within a row draws nothing new.
- **Loading** (`nextNeed`, `TimelineLoader`, 120 ms after the scroll settles, nothing while a dialog is open): the
  next page when the screen reaches past the run's end; the months just above when fewer than `JUMP_AFTER` (600) files
  lie between; else a new run at the month shown. Dragging the scrubber across years loads only where it stops.
- **Days**: the first file of each day (on the camera's clock) carries a day label; not a separate row, so heights
  stay known before loading.
- **Scrubber** (`role="slider"`): years at their fractions of the height, a thumb at the screen's place, a bubble with
  the month under the pointer; press or drag goes there (pointer capture). Phones (≤ 640 px): the thumb alone, the
  years while dragging.
- **Keys** (`TIMELINE_KEYS`, sheet area `timeline` from `sfe-timeline`): `,` `.` month after/before, `<` `>` year.
- **Position restore**: `load(restore)` doesn't load `restore.loaded` items in the timeline; it keeps the state
  (`ListingTimeline.restore`) and the component scrolls to `scrollY` once the counts are known (heights depend only
  on them and the width), loading there.
- **Change feed**: `ListingStore.refresh` leaves the timeline alone; the component listens (`ChangeFeed.listen`, own
  changes too) to folders at or below its path and, a second after the last one, reads the counts again and loads the
  run again from where it started.
- Undated files come last (the search's second part) in a section "Without a date taken".

## Left for later

- Days grouped in rows of their own (heights would depend on loading).
- A month bigger than `JUMP_AFTER` jumped into near its end is read page by page from its start.
- Connections: no dates, no timeline (the view falls back to the grid there).

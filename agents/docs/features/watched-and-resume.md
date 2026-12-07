# Watched state, reading progress and resume position (per account)

Code: server `src/Sfe.Core/Marking/` (`PlaybackService`, `PlaybackRows`, `PlaybackRules`, `PlaybackModels`,
`AccountMarks`, `ContinueList`), route `MyAccount/ContinueEndpoints.cs`, entity `Data/Entities/Marks/PlaybackState.cs` (model in `FileMarkModel`), search `Search/MarkFilter.cs`
(`MarkKind.Watched`), `SearchMarkTerms`, `SearchAccounts`; routes `Api/Endpoints/MyAccount/PlaybackEndpoints.cs`,
`Endpoints/Browsing/ListingMarks.cs`, `Security/RightChecks/FavouriteAccounts.cs` (`PlaybackAccount`); cleanup in
`FavouriteCleanup`. Client `library/marks/` (`PlaybackMarks`, `PlaybackMarkComponent`, `MarkCommands.watched`),
`player/playback/` (`MediaPlayback`, `PlaybackReports`, `resume-choice.ts`, `ResumeOfferComponent`),
`search-explain/search-marks.ts`, `styles/marks.css`, `styles/video-player/feedback.css`; readers
`formats/reading-progress.ts` (`ReadingProgress`), `library/marks/read-documents.ts`, the PDF and EPUB views; dashboard
`dashboard/widgets/continue-widget.component.ts`. Tests: `PlaybackTests`, `PlaybackServiceTests`,
`ReadingProgressTests`, `playback-marks.spec.ts`, `media-playback.spec.ts`, `search-explain.spec.ts`,
`pdf-view.component.spec.ts`, `epub-view.component.spec.ts`, `continue-widget.spec.ts`, e2e `watched.spec.ts`,
`reading-progress.spec.ts`. User docs: `docs/user-guide/video-player.md#resume-and-watched-files`,
`docs/user-guide/text-files.md#where-you-stopped-reading`, `docs/user-guide/browsing.md#dashboard`,
`docs/reference/search-syntax.md`. Epic steps C1.1–C1.3 (2026-12), built from behaviour only.

## Data

- Table `PlaybackStates` in **each space's index database**: `FileId` (FK to `Files`, cascade), `UserId` (accounts'
  id, no FK), `Position`, `Duration` (seconds, `double`; null = unknown), `Finished`, `UpdatedAt` (UTC). Key
  (FileId, UserId); index (UserId, UpdatedAt): the account cleanup, and a "continue watching" list (C1.3).
- **Its own table, not `FileMarks`** (decided 2026-12-06): a `FileMarks` row *is* a favourite (QW3.5 dropped its
  columns), and this row is written every 15 s while something plays; its right is another one too.
- Migration `PlaybackStates` (SQL Server and PostgreSQL); SQLite gets the table and index from `DatabaseSchema`
  (`PlaybackTests.AnUpdatedInstallGetsTheTableAndTheRight` drops them).
- Follows the index row: renames and moves in SFE keep the id; a file deleted takes its rows (cascade). **Not kept**
  for missing files, the trash or duplicate removals (unlike favourites): a lost resume position is cheap, a
  restored file starts unwatched. Deleted accounts: `FavouriteCleanup` removes their rows too (same worker).

## Rules

- **Finished** (`PlaybackRules.IsFinished`, mirrored by the client's `isFinished`): stopped within
  max(30 s, 5 % of the length) of the end **and** past the middle (a 20 s clip isn't watched at its start); or a
  report with `ended`. Once finished it stays so until **Mark as unwatched** (a replay doesn't undo it).
- Length: the report's, else the row's, else the index's `Files.Duration`; 0 counts as unknown (the index writes 0
  for a file it couldn't probe). The position is capped at the length.
- **Server throttle**: a report of the same file by the same account less than 5 s (`MinInterval`) after the last
  write is not written (the stored state is answered), unless it finishes the file. DB-based (the row's `UpdatedAt`),
  no memory state.
- Mark as watched: `Finished = true`, `Position = 0` (nothing to resume). Mark as unwatched: the row is deleted.

## API and right

- `PUT me/playback` `{ path, position, duration?, ended? }` → `{ path, position, duration, finished }`;
  `PUT me/playback/batch` `{ paths, watched }` → each (≤ 1000, `MarkTargets`). 404 for a folder or a file not there
  or not allowed; 400 for a missing/negative position, a length ≤ 0, a missing `watched`, an unindexable file.
- Right **`account.playback`** (since 23, Members, Write, AtFolder Read). **Not for guests**: a visitor has no account
  to keep it for, and a guest account is often shared by several people.
- Listings, searches, timeline's On this day and single-item answers carry `playback` (`{ position, duration,
  finished }`, null = never played) for the asker: `ListingMarks.AttachAsync` → `AccountMarks` (favourites then
  playback, one query each per page).
- Search `watched:yes|no` (`MarkFilter`, negatable): the asker's `Finished` rows (`ISearchableFile.HasPlayback`;
  connection files never match). `SearchAsk.PlaybackAccount`, `TagScope.PlaybackAccount` and
  `SearchAccounts` carry the account to `SearchPredicateBuilder`; the timeline's cache key includes it.

## Client

- `PlaybackMarks` (root, initial bundle): `canTrack` (video/audio of the library, the right), `state`, `progress`,
  `watched`, an overlay by path of what this tab learnt (the player's reports win over the listing's), `setWatched`.
- Tiles and rows: `sfe-playback-mark` over the picture (thin bar, or a tick once watched; nothing otherwise).
- Item menu **Mark as watched / Mark as unwatched** (`watched` in `ItemCommands`, group organise, after Rating),
  hidden for anything but video/audio files; acts on the selection like the other entries. Not in the selection bar
  (no room).
- Players (lazy chunks): `MediaPlayback`, built in the player's injection context from `playbackOf` (the viewer
  passes `shown`, the player page a minimal item); it reads the item once. Video: `PlayerSource.startAt` =
  `startAt || kept.from()` (a renamed file's position wins); audio: seeks once its metadata loads. Reports: every
  15 s while playing, on `pause` and `ended`, and on leaving (destroy, `pagehide`, hidden tab) with
  `fetch(keepalive)` (`Api.reportPlaybackOnLeave`; `sendBeacon` can't send `X-SFE-Request`). Its `DestroyRef`
  callback is registered before the player's own, so the last report is read before the player empties the element.
- **Resume where I left off** (per browser, `sfe.player.resume`: `ask` default, `always`, `never`), in the players'
  menu (right click, the viewer's ⋮). `ask` resumes and shows `sfe-resume-offer` ("Playing from 1:20." + Start over)
  for 8 s; nothing under 10 s (`MIN_RESUME_SECONDS`) or for a watched file. Per browser rather than per account, as
  Play next and Cinema mode: a phone and a TV may want different behaviour, and no setting or schema is needed.
- `video-player.component.ts` sits at the 400-line limit: the size and frame name helpers moved out first.

## Documents (C1.3)

- PDFs and EPUB books use **the same rows** (`PlaybackRules.IsDocument`: by the file's extension, so the server knows
  which rules apply): a PDF's `Position` is its page (1-based), `Duration` its pages; a book's `Position` is the
  percentage read (0–100, one decimal), `Duration` 100, and **`Place` its CFI** (column added by migration
  `ReadingPlaces`, ≤ 512 characters, null for every other file). Why a CFI: it is epub.js' own address of a spot in
  the text, the same whatever the layout, text size or window, and known at once (a percentage maps back to a place
  only once epub.js has counted the book's locations, seconds for a big book); the percentage still comes along for
  the tile's bar and the Continue card. Until the locations are counted, the percentage is guessed from the chapter
  and the page in it (`EpubPlace.fraction`).
- **Read** (`PlaybackRules.IsRead`, client `isRead`): position ≥ length (the last page), or `ended` (the reader sends
  it when the last page shows, or epub.js says `atEnd`). Never the films' near-the-end rule (page 96 of 100 is not
  read). No fallback to the index's `Duration` for documents.
- Reports as the players' (`PlaybackReports` with `document`): every 15 s if the page or place changed, at once when
  the end is reached, on leaving with `fetch` keepalive. Opening is not reading: a PDF reports from page 2, a book
  from 0.1 %.
- Opening (`ReadingProgress.opening`): the account's row when it started the document; else this browser's own place
  (`sfe.pdf.pages`, `sfe.epub.places`: still written, and the only one for guests, connections' files, archive
  entries); from the start when the row says read, or when **Resume where I left off** is `never` (the same
  `sfe.player.resume` as the players: no setting of its own; `ask` resumes silently, since the reader's page box
  shows where). The viewer's ⋮ menu offers the choice for documents too (`storedResumeEntry`).
- Words: **Mark as read / unread** when every target is a document (else watched), "documents marked as read", tile
  labels "You have read …". Search `read:` is **another name for `watched:`** (same `Finished` rows, negatable, same
  SQL): one term would surprise a person searching books, two predicates would split one table for nothing.
- Comic books (C4, [comic-reader](comic-reader.md)) use the same rows as a PDF: page / pages, `Place` null; a folder read as a comic keeps no row (the browser's page only).

## Continue (dashboard)

- `GET me/playback/continue?limit=` (12 by default, ≤ 50, right `account.playback`): `ContinueList` reads the
  account's unfinished rows by `UpdatedAt` descending, joined to `Files` with the folder rules' SQL filter
  (`WhereVisible`), `Take(limit × 2)` (one query on the (UserId, UpdatedAt) index); then per item `Seen` and
  `MarkRoutes.IsFileAllowed` (the right at the file, the file still on disk), cut to `limit`, playback and favourites
  attached. Nothing proportional to the library: at most 100 rows, 100 path checks.
- Card `continue` (lazy chunk, first in the second column of `DEFAULT_LAYOUT`; saved layouts get it from **Add a
  card**): name, "Page 12 of 300" / "37 % read" / "12:40 of 45:00", a thin bar; a click reveals the file in its
  folder's viewer, which resumes it.

## Left for later

- Files of connections keep no playback.

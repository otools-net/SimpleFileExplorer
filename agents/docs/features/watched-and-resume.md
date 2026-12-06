# Watched state and resume position (per account)

Code: server `src/Sfe.Core/Marking/` (`PlaybackService`, `PlaybackRows`, `PlaybackRules`, `PlaybackModels`,
`AccountMarks`), entity `Data/Entities/Marks/PlaybackState.cs` (model in `FileMarkModel`), search `Search/MarkFilter.cs`
(`MarkKind.Watched`), `SearchMarkTerms`, `SearchAccounts`; routes `Api/Endpoints/MyAccount/PlaybackEndpoints.cs`,
`Endpoints/Browsing/ListingMarks.cs`, `Security/RightChecks/FavouriteAccounts.cs` (`PlaybackAccount`); cleanup in
`FavouriteCleanup`. Client `library/marks/` (`PlaybackMarks`, `PlaybackMarkComponent`, `MarkCommands.watched`),
`player/playback/` (`MediaPlayback`, `PlaybackReports`, `resume-choice.ts`, `ResumeOfferComponent`),
`search-explain/search-marks.ts`, `styles/marks.css`, `styles/video-player/feedback.css`. Tests: `PlaybackTests`,
`PlaybackServiceTests`, `playback-marks.spec.ts`, `media-playback.spec.ts`, `search-explain.spec.ts`, e2e
`watched.spec.ts`. User docs: `docs/user-guide/video-player.md#resume-and-watched-files`,
`docs/reference/search-syntax.md`. Epic steps C1.1–C1.2 (2026-12), built from behaviour only.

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

## Left for later

- C1.3: reading progress (PDF, EPUB, comics) on the same table, a "Continue watching" dashboard widget.
- Files of connections keep no playback.

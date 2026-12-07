# Video markers and A-B loop

Code: server `src/Sfe.Core/Videos/VideoMarkerService.cs` (`MarkerChange`), entity
`Data/Entities/Videos/VideoMarker.cs` (`VideoMarkerModel`, `SfeDbContext.Markers.cs`), cleanup in
`Marking/FavouriteCleanup.cs`, routes `src/Sfe.Api/Endpoints/Videos/MarkerEndpoints.cs` (`MarkerContracts`); client
`src/app/player/tracks/` (`PlayerMarkers`, `MarkerPanelComponent`, `marker-texts.ts`; dots and band in
`SeekMarksComponent`), `styles/video-player/markers.css`, `seek-marks.css`. Tests: `VideoMarkerTests`,
`player-tracks.spec.ts`. User docs: `docs/user-guide/video-player.md#markers-and-a-b-loop`. Epic step C3.4 (2026-12).
Chapters, tracks and subtitles: [video-tracks](video-tracks.md).

## Data

- Table `VideoMarkers` in **each space's index database**: `Id`, `FileId` (FK to `Files`, cascade), `UserId` (the
  accounts' id, no FK; **null = shared** with everyone who sees the video), `Seconds` (`double`), `Label` (≤ 100,
  null = the time alone), `CreatedBy`, `CreatedAt` (UTC). Indexes (FileId, UserId) for a video's list, (UserId) for
  the account cleanup.
- Migration `VideoMarkers` (SQL Server and PostgreSQL, 2026-12-07); SQLite gets the table and both indexes from
  `DatabaseSchema` (`VideoMarkerTests.AnUpdatedInstallGetsTheTableAndTheRight` drops them).
- Follows the index row like `PlaybackStates`: renames and moves in SFE keep the file id; a deleted file takes its
  markers (cascade). Not kept for missing files nor the trash (a restored video has none). A deleted account's own
  markers go with `FavouriteCleanup` (same worker as favourites and playback); shared ones stay.
- At most 200 markers of each kind per video (`MaxPerVideo`: the account's own, and the shared ones); a list reads
  at most 400 rows. Nothing per folder.

## Routes and rights

- `GET videos/markers?path=` (`files.view` at the video): the shared markers and the caller's own, by time, each with
  `shared` and `editable`. A file not in the index has none (no indexing on reading). Guests see shared ones.
- `POST videos/markers` `{ path, seconds, label?, shared? }` → 201: one's own needs **`account.playback`** at the
  video (it is per-account playback data, like what one watched); a shared one the new right **`files.markers`**
  ("Mark moments in videos for everyone", since 27, Members, Write, not for guests). The video is indexed first
  (`MarkTargets.IndexAsync`, as favourites).
- `PATCH videos/markers/{id}` `{ seconds?, label? }` (empty label clears it) and `DELETE videos/markers/{id}`: one's
  own with `account.playback`, a shared one with `files.markers`, both at the video; another account's own marker is a
  404 (never seen). The client has no rename yet: the panel adds and removes only.

## Player

- `PlayerMarkers` is made by `PlayerTracks` (same host: path, position, seek): it lists the markers after the first
  render, for a file of the library only (`markable`; the Markers button shows only then). Adding rounds the position
  to 0.1 s.
- `MarkerPanelComponent` is inside the player (shows in full screen), `phone-sheet` on phones with a `sheet-backdrop`;
  `data-owns-keys` so the viewer lets the name field have its keys, and `VideoPlayerComponent.handleKey` ignores keys
  typed in a text field (`typingIn` in `player-keys.ts`: the player page passes every key to the player). Closed by
  its ×, Esc, the button, or a press outside.
- **A-B loop**: client only, lost when the video closes. `loop` exists once A < B by 0.5 s or more; at each
  `timeupdate` past B the source seeks to A (a conversion seeks inside what arrived, else asks again from A). Setting
  A after B (or B before A) drops the other end.
- Seek bar: a dot per marker above the track (white: own, accent: shared), the loop as a band.

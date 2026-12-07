# 7. Video, music and reading

Research items C1–C6 ([research](../feature-research-2026-12.md)). Seen in Jellyfin, Navidrome, Komga, Kavita,
Calibre-web, Stash (GPL/AGPL: clean room) and copyparty (MIT) ([clean-room](../clean-room.md)). Built from the OPDS,
Subsonic API and Media Session specifications. Every step also follows the list in the [README](README.md).

Already on `edge` (media-tools plan): SFE's own audio player in the viewer, Play next, the Media Session API. C2
builds on it.

## C1. Watched state and resume position — M

- [x] **C1.1 Data and API.** `PlaybackStates` (user, file id, position, duration, finished, updated) per space;
  `PUT api/me/playback` throttled (the player reports every ~15 s and on pause/leave); attached to listing pages in
  one batch like tags; followed through moves. Right `account.playback`.
- [x] **C1.2 Player and tiles.** Video and audio resume (ask or resume silently: a setting), progress bar and
  "watched" tick on tiles, "Mark as watched / unwatched" in menus, `watched:no` term (negatable).

C1.1–C1.2 done 2026-12-06 ([watched-and-resume](../../features/watched-and-resume.md); `ca00f707`, `ae4d2f76`, index
migration `PlaybackStates`): own table (a `FileMarks` row is a favourite), key (FileId, UserId), index (UserId,
UpdatedAt) for C1.3; kept through moves, not for missing files or the trash; right `account.playback` (since 23,
not for guests); reports < 5 s apart not written unless they finish; finished = within max(30 s, 5 %) of the end
and past the middle, or ended; `PUT me/playback` and `me/playback/batch` (≤ 1000); `ListingFavourites` renamed
`ListingMarks`; resume setting per browser (`sfe.player.resume`: ask (default) / always / never), "Start over" for
8 s, files stopped before 10 s start over; leaving reports by `fetch` keepalive (`sendBeacon` can't send
`X-SFE-Request`); Mark as watched in item menus (not the selection bar). +8 kB first download.
- [x] **C1.3 Reading progress** for PDF and EPUB pages (and C4 comics) on the same table; "Continue" dashboard
  widget. Docs.
  Done 2026-12-06 (`19619bd3`, index migration `ReadingPlaces`: `PlaybackStates.Place`, ≤ 512): PDF page/pages,
  book percent/100 + EPUB CFI in `Place` (stays right whatever the layout); documents (pdf, epub by extension) read
  only at the last page or when the reader reports the end, never the films' near-the-end rule; no row on just
  opening; `read:` = `watched:`; documents follow `sfe.player.resume` (never → start, otherwise silent resume), the
  account's row over the browser's own place (kept for guests, connections, archive entries); Mark as read/unread
  when every target is a document; card `continue` (`GET me/playback/continue`, 12 by default, ≤ 50; one query on
  (UserId, UpdatedAt) with the folder-rule filter, `limit × 2`, rights per item), first in the default layout's
  second column; task notices for B5's tasks. +3.2 kB first download (930.5 kB). SFE has no comic reader: C4 stores
  page/pages like a PDF. Note: `measure.mjs --check` counts the `\r` of CRLF worktrees in line lengths.

## C2. Music — M/L

- [x] **C2.1 Tags.** ATL.NET (MIT; check the version added; not TagLibSharp, LGPL), or ffprobe (already
  present), at scan time; columns artist/album/title/track/year/genre; backfill task;
  `artist:`, `album:` terms.
  Done 2026-12-07 ([music-tags](../../features/music-tags.md); `f746fef9`, index migration `MusicTags`): **SFE's
  own tag reader** from the public specs (ID3v2.2–2.4, ID3v1, APE, Vorbis comments in FLAC/Ogg/Opus, MP4, RIFF
  INFO, ASF), format from the first bytes, covers skipped by seeking, 16 MB / 10 s bounds — not ATL.NET (MIT, but its
  `Ude.NetStandard` dependency is Mozilla's MPL/GPL/LGPL code with no licence file), not TagLibSharp (LGPL), not
  ffprobe (~75 ms a file, ffmpeg optional); nine columns on `Files` (`TrackTitle`, `Artist`, `AlbumArtist`, `Album`,
  `TrackNumber`, `DiscNumber`, `ReleaseYear`, `Genre`, `MusicTagsVersion`), `IX_Files_Artist`; `artist:` (album
  artist too), `album:`, `genre:`, `year:` (ranges), negatable; **Artist** sort (artist then path, escaped cursor;
  a four-column Artist/Album/Track keyset wasn't cheap); `item.music` in listings, search, properties, details
  panel, player title and Media Session; task "Read music tags" (worker at 3 min). +2 kB first download (932.5 kB).
  Left: the task/backfill/worker repeat photo details' code (a shared base later, as a refactoring).
- [x] **C2.2 Mini player.** A persistent player outside the router outlet that keeps playing while browsing, a queue
  ("Play folder", "Add to queue", shuffle, repeat), reusing `sfe-audio-player` and its Media Session link; gapless
  with two audio elements if it holds.
- [x] **C2.3 Playlists.** Read `.m3u8`/`.m3u` files (relative paths resolved, missing entries shown), save the queue
  as one in a folder the user picks: no new storage.
  C2.2–C2.3 done 2026-12-07 ([mini-player](../../features/mini-player.md), [playlists](../../features/playlists.md);
  `ebb0a67f`, no migration, no right, no dependency): the bar sits in `App` outside the outlet (`@defer`), plays
  across pages but not a reload (queue paths kept per browser, `sfe.player.queue` ≤ 500, back paused); one
  `sfe-audio-player` per track (reports, resume and Media Session unchanged); Play folder pages 200 at a time, a
  rolling window of 1 000; shuffle of loaded tracks, repeat off/all/one; the viewer's "Keep playing while you
  browse"; keys Shift+P, `<`, `>`, Shift+Q; `--mini-player-h` lifts the selection bar, toasts and scrubber; **no
  gapless** (a second player would have to hand over reports and Media Session; MP3/AAC padding anyway). Playlists:
  `GET files/playlist` (`files.view`, ≤ 2 MB, ≤ 5 000 entries; relative paths with `/` or `\`, absolute/`file:`
  only inside the library on this server, web addresses never followed, not-allowed shown as missing); a playlist
  opens as its track list; "Save as a playlist…" is an upload (`files.upload`, relative paths, `#EXTINF`). Left:
  next track on a locked phone screen untested (iOS may stop it); the save's name-clash question needs a listing.
  +4.2 kB first download.
- [ ] ~~**C2.4 Subsonic-compatible API**~~ not built (owner, 2026-12-05). For Symfonium, DSub and similar apps; token auth.

## C3. Video tracks, chapters, speed, markers — M

- [x] **C3.1 Streams and chapters** from ffprobe exposed; chapters on the seek bar.
  Done 2026-12-07 ([video-tracks](../../features/video-tracks.md); `5378b427`, no migration): chapters and tracks
  from `ffmpeg -i` (SFE only finds ffmpeg, not ffprobe); ≤ 500 chapters, 32 tracks a kind, 120-character titles, kept
  in memory for the last 256 videos; `GET videos/tracks` (`files.view`) also lists `Film.srt`/`Film.vtt` beside the
  video; chapter gaps and names on the seek bar. Speed was already there (0.5×–2×). Player split first
  (`PlayerSpeed`, `PlayerGestures`).
- [x] **C3.2 Audio track choice** through the stream conversion ([video-streams](../../features/video-streams.md)).
  Done (`eda031b2`): `streaming/play?audio=N` maps `0:a:N?`; picking a track other than the default switches to the
  conversion from where the video is; offered only with streaming on and more than one track.
- [x] **C3.3 Embedded subtitles** extracted to WebVTT by ffmpeg, cached like trickplay; a subtitle menu.
  Done (`45ca2ffb`): `SubtitleExtractor` caches WebVTT under `subtitles/{key}/…`, 2 runs at once; `GET
  videos/subtitles` (`files.view`); media-captions (lazy) parses, cues on the player's own text track shifted by the
  conversion's offset; off by default. Left: picture subtitles, `Film.en.srt` names, cache cleaning on delete.
- [x] **C3.4 A-B loop and markers.** Markers table (file id, time, label, user or shared) on the trickplay bar.
  Done (`1c2d7e2e`, `073732d8`, index migration `VideoMarkers`; [video-markers](../../features/video-markers.md)):
  own markers (`account.playback`) or shared (new right `files.markers`, since 27); follow moves, go with deleted
  files and accounts; Markers panel (a sheet on phones), dots on the seek bar, A-B loop. Fix `b0198a2f`: indexing
  outside scans retries three times (a 500 found by e2e). Left: renaming in the panel, connections/archives/shares.
  First download 964.7 kB.

## C4. Comic and manga reader — S/M

- [x] **C4.1** A reader in `app/formats/` for CBZ/CBR/CB7 and folders of images: natural sort, page/scroll modes,
  double page, right-to-left, fit width, prefetch; first image as the thumbnail (check it already is). Progress
  through C1.3 when it exists.
  Done 2026-12-07 ([comic-reader](../../features/comic-reader.md); `de977e64`, `992d902f`; no migration, right or
  dependency): `GET files/comic/pages` (catalog, natural order by path segment, ≤ 10 000 pages among ≤ 100 000
  files) and `GET files/comic/page/…` (pictures inline with `files.view` only, decided like the EPUB route; explore
  entries keep `files.download`); first page as thumbnail (`ComicCovers`, ≤ 32 MB, ≤ 256 MB skipped in solid
  archives); CBZ/CB7/CBR/CBT (RAR through SharpCompress, read only); one or two pages or scroll, fits, right to left,
  3 + 1 pages loaded ahead; folders through "Read as a comic" on the view page (`asComic=1`); progress like a PDF,
  none for folders. Left: encrypted comics, connections and shares, direction from ComicInfo.xml.

## C5. OPDS catalogue — not built (owner, 2026-12-07)

- [ ] ~~**C5.1** OPDS 1.2 Atom feeds per folder and a search feed (keyset paged), EPUB/PDF/CBZ acquisition links;
  basic auth with an access token as password; right `files.opds`; tested with KOReader. Docs.~~
  Not built (owner, 2026-12-07).

## C6. Casting and TV — not built (owner: C6.1 2026-12-07, C6.2 2026-12-05)

- [ ] ~~**C6.1 Remote Playback API and AirPlay** (`x-webkit-airplay`) on the video element, with external-player file
  tokens so the TV can fetch; no Google Cast SDK ([fully-local](../fully-local.md)).~~ Not built (owner, 2026-12-07).
- [ ] ~~**C6.2 DLNA/UPnP media server**~~ not built (owner, 2026-12-05). SSDP discovery, a read-only content directory
  for one chosen folder, opt-in, Local mode only.

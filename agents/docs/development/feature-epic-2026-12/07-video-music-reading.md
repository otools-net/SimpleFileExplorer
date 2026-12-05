# 7. Video, music and reading

Research items C1–C6 ([research](../feature-research-2026-12.md)). Seen in Jellyfin, Navidrome, Komga, Kavita,
Calibre-web, Stash (GPL/AGPL: clean room) and copyparty (MIT) ([clean-room](../clean-room.md)). Built from the OPDS,
Subsonic API and Media Session specifications. Every step also follows the list in the [README](README.md).

Already on `edge` (media-tools plan): SFE's own audio player in the viewer, Play next, the Media Session API. C2
builds on it.

## C1. Watched state and resume position — M

- [ ] **C1.1 Data and API.** `PlaybackStates` (user, file id, position, duration, finished, updated) per space;
  `PUT api/me/playback` throttled (the player reports every ~15 s and on pause/leave); attached to listing pages in
  one batch like tags; followed through moves. Right `account.playback`.
- [ ] **C1.2 Player and tiles.** Video and audio resume (ask or resume silently: a setting), progress bar and
  "watched" tick on tiles, "Mark as watched / unwatched" in menus, `watched:no` term (negatable).
- [ ] **C1.3 Reading progress** for PDF and EPUB pages (and C4 comics) on the same table; "Continue" dashboard
  widget. Docs.

## C2. Music — M/L

- [ ] **C2.1 Tags.** ATL.NET (MIT; check the version added; not TagLibSharp, LGPL), or ffprobe (already
  present), at scan time; columns artist/album/title/track/year/genre; backfill task;
  `artist:`, `album:` terms.
- [ ] **C2.2 Mini player.** A persistent player outside the router outlet that keeps playing while browsing, a queue
  ("Play folder", "Add to queue", shuffle, repeat), reusing `sfe-audio-player` and its Media Session link; gapless
  with two audio elements if it holds.
- [ ] **C2.3 Playlists.** Read `.m3u8`/`.m3u` files (relative paths resolved, missing entries shown), save the queue
  as one in a folder the user picks: no new storage.
- [ ] ~~**C2.4 Subsonic-compatible API**~~ not built (owner, 2026-12-05). For Symfonium, DSub and similar apps; token auth.

## C3. Video tracks, chapters, speed, markers — M

- [ ] **C3.1 Streams and chapters** from ffprobe exposed; chapters on the seek bar.
- [ ] **C3.2 Audio track choice** through the stream conversion ([video-streams](../../features/video-streams.md)).
- [ ] **C3.3 Embedded subtitles** extracted to WebVTT by ffmpeg, cached like trickplay; a subtitle menu.
- [ ] **C3.4 A-B loop and markers.** Markers table (file id, time, label, user or shared) on the trickplay bar.

## C4. Comic and manga reader — S/M

- [ ] **C4.1** A reader in `app/formats/` for CBZ/CBR/CB7 and folders of images: natural sort, page/scroll modes,
  double page, right-to-left, fit width, prefetch; first image as the thumbnail (check it already is). Progress
  through C1.3 when it exists.

## C5. OPDS catalogue — S/M

- [ ] **C5.1** OPDS 1.2 Atom feeds per folder and a search feed (keyset paged), EPUB/PDF/CBZ acquisition links;
  basic auth with an access token as password; right `files.opds`; tested with KOReader. Docs.

## C6. Casting and TV — M

- [ ] **C6.1 Remote Playback API and AirPlay** (`x-webkit-airplay`) on the video element, with external-player file
  tokens so the TV can fetch; no Google Cast SDK ([fully-local](../fully-local.md)).
- [ ] ~~**C6.2 DLNA/UPnP media server**~~ not built (owner, 2026-12-05). SSDP discovery, a read-only content directory
  for one chosen folder, opt-in, Local mode only.

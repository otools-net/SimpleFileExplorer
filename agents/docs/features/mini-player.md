# Music player (mini player and queue)

Code: client `src/app/player/mini/` (`MiniPlayerShell` eager; `PlayQueue`, `queue-tracks.ts`, `folder-source.ts`,
`queue-storage.ts`, `MiniPlayerComponent`, `QueueSheetComponent`, `SavePlaylistDialog`, `HandOver`,
`mini-player-keys.ts`, `mini-player-key-bindings.ts`, `mini-player-page.ts`, `queue-commands.ts`, `playable.ts`),
`player/audio-sound.ts`, `App` (the `@defer`), `styles/mini-player.css` (the component's style, not in
`styles.css`). Tests: `queue-tracks.spec.ts`, `play-queue.spec.ts`, `playlist-text.spec.ts`, `folder-menu.spec.ts`,
`key-registry.spec.ts`, e2e `mini-player.spec.ts`. User docs: `docs/user-guide/video-player.md#music-player`,
`keyboard.md#music-player`, `managing-files.md` (menu rows). Epic step C2.2 (2026-12), built from behaviour only.
Playlists: [playlists](playlists.md).

## Shape

- `<sfe-mini-player>` is in `App`, outside the router outlet, in `@defer (when miniPlayer.shown())`: the music goes
  on across page changes, **not across a reload** (the queue comes back paused, see below). Hidden on a share link's
  page (`guestPage`) and while no config is loaded (sign-in page).
- First download: `MiniPlayerShell` (`shown`, `playing`, `queue()` = `import('./play-queue')` +
  `injector.get(PlayQueue)`), `QueueCommands` (menu entries, mostly texts), `isPlayable`, one icon: +4.2 kB raw
  (941.9 → 946.1 kB) with the playlist format's entry. The player, the queue, the sheet and the save dialog are one
  lazy chunk, loaded when something is queued or at the start when this browser kept a queue.
- **One `sfe-audio-player` per track** (`@for` over `[start]`, tracked by `TrackStart.serial`): `MediaPlayback`
  reads its item once at the player's first render and sends its last report when the player goes, so a new player
  per track keeps C1's reports and resume right without a change there. The audio player's inputs for it: `queued`
  (skip buttons of the system emit; its Loop button hidden: repeat one is `[loop]`), `startAt` (a hand-over or a
  restored position; `startFrom` seeks once metadata loads), `autoplay` (false for a restored queue), `sound` (a
  mutable `AudioSound` the player reads at start and writes on volume/speed changes, so volume carries over).
- **No gapless playback.** Not with two audio elements: each track's player owns the reports and the Media Session,
  a second preloaded hidden player would have to stay silent in both and hand them over at the switch; and MP3/AAC
  encoder delay and padding make a gap anyway unless the audio is decoded and trimmed with Web Audio. The gap is the
  time to load the next file (a few hundred ms locally). Said in the user docs.
- Risk to check on a real phone: the next track's new `<audio>` starts with `play()` while the screen is locked.
  Android Chrome allows it (the page has played sound); iOS Safari may refuse it (the viewer's Play next has the same
  shape).

## Queue (`queue-tracks.ts`, pure; `PlayQueue`)

- `QueueState { tracks, index, shuffle, repeat }`; a `QueueTrack` has its own `key` (a file may be queued twice) and
  `seq` (its place without shuffle). Shuffle on: the tracks **after** the one playing are shuffled in place (the
  queue sheet shows the real order); off: they are sorted back by `seq`. Tracks added while shuffling go to random
  places among those not played. Play next inserts after the current one with fractional `seq`s, then renumbers.
- Repeat `off | all | one` (button cycles). One: the element loops (no `ended`), a skip still moves (and wraps).
  All: wraps at the ends. Off: nothing after the last track (the bar stays, paused).
- **Play folder** (`playFolder(path)`, the item menu of a folder, the folder's own menu and folder links through
  `FolderLinkMenu.shared`): `GET browse` pages of 200 (`SOURCE_PAGE`) in the listing's sort (name for a search or
  the timeline), audio files kept; up to 5 pages read to find the first audio file, else a toast. The next page is
  asked when 3 tracks or fewer are left (`AHEAD`), once at a time. **Rolling window**: at most 1000 tracks
  (`MAX_TRACKS`); past that, tracks played long ago leave from the start (never the 50 before the one playing).
  Shuffle covers the tracks loaded so far.
- `playListed(item, at)`: the listing's loaded items from `item` on, the source continuing at the listing's offset
  (`listingSource`; none for a search, the timeline or a connection). Used by the viewer's **Keep playing while you
  browse** (`HandOver`, the audio player's button and menu entry when `listed`): closes the viewer (its player sends
  its last report), the mini player starts at the same second.
- Menus (`QueueCommands`, group `play` of `ItemCommands`): `playFolder` (one folder; hidden for the folder listed
  when it is fully loaded with no audio), `playPlaylist`, `playAfter` (only while a track is in the player:
  `shell.playing`), `addToQueue` (starts playing when nothing did). Library files only (no connection, not
  `all`), right `files.view` (no right of its own: playing is viewing). Toasts say what was added.
- Another `<audio>`/`<video>` starting with sound pauses the mini player (`pauseForOtherMedia`, a capture listener
  for `play`); muted hover previews don't.
- Unplayable track: a toast and the next one, until as many failed in a row as the queue holds.

## Kept per browser (`queue-storage.ts`)

- `sfe.player.queue`: `{ v: 1, paths, index, position, shuffle, repeat, source }`, **paths only** (≤ 500 around the
  current track), written on every change and on `pagehide` (`PlayQueue.keep`, the position from `follow`). Read at
  the start: the shell shows the player at once, the queue comes back paused at the position, its current track
  described by `GET files/properties` (tags, playback); the other tracks show their names until played. **Close the
  player** clears it.

## Layout

- A dark bar (`#14161b`, the players' colours) across the bottom, `z-index` 23. `--mini-player-h` on the root (its
  height, set a frame after its `ResizeObserver` fires: set inside the callback it raised "ResizeObserver loop"
  errors on the desktop e2e) lifts the body's end (`padding-bottom`), the selection dock (also `responsive.css`'s
  phone rule), the operations panel, the toasts, the scroll progress, the timeline scrubber and the details panel and
  sidebar heights (`tag-sidebar.css`).
- The audio player inside is a grid: seek bar on top, title/byline, times, its overflow row (play and mute stay).
  Phones (≤ 640 px): title, play, next and the queue button; shuffle, repeat, Save and Close are in the queue sheet
  (a phone sheet with its backdrop). The seek bar is 24 px tall on touch screens (tap targets).
- The queue sheet lists every track (≤ 1000 rows, no virtual list); a desktop closes it with Esc (`closeQueue`).

## Keys (`MINI_PLAYER_KEYS`, sheet area `mini`)

- Shift+P play/pause, `<` / `>` previous/next, Shift+Q queue, Esc closes the queue; on every page while the bar
  shows, not in fields, not while a dialog (the viewer) is open (`runMiniKey`). Keys inside the bar go to the audio
  player's own (`handleKey`: K, J, L, M) first. The sheet shows the area when `sfe-mini-player:not([hidden])` is
  there, not behind the viewer.

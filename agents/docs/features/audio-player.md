# Audio player

Code: `src/app/player/audio-player.component.ts` (+ `.html`), `audio-player-texts.ts`, `styles/audio-player.css`;
used by `library/viewer/viewer.component.html` and `formats/archive/archive-view.component.html`. Tests:
`audio-player.component.spec.ts`, `viewer-audio.spec.ts`, e2e `audio.spec.ts`. User docs:
`docs/user-guide/video-player.md#audio-files`.

- Its own component, not a mode of `VideoPlayerComponent` (whose half is about a picture: full screen, cinema, frames,
  trickplay, controls that hide). It shares what needs no picture: `SeekBar` (given a `SeekSource` over the audio
  element, offset 0, and `NO_PREVIEW`), `runPlayerKey` (F, S, C left out: optional actions), `seekEntry`,
  `speedEntry`, `loopEntry` with `audioTexts`, and the control row's classes (`.player-row`, `.player-button`,
  `.player-seek`, `.player-toggle`), which aren't scoped to the video player.
- `audioTexts` = `playerTexts` with the hints that name what plays saying "the audio file"; `audioOnlyTexts` for the
  volume and labels only it has.
- Controls always show; times under the seek bar (not in the row). The row is an overflow row: the volume slider has
  priority -1 and no menu entry (it leaves first, alone); Play and Mute stay.
- The volume slider is 32 px high on touch screens (`pointer: coarse`), as the Flash player's: 16 px failed the 24 px
  tap target in landscape, the only phone width where it shows (it leaves first on a phone held upright).
- Speed opens the app's context menu (`ContextMenu.toggle`, kind `overflow`) with `speedEntry`'s rates: a sheet on
  phones, no popup of its own as the video has.
- Starts playing when shown (`play()` after the first render; refused autoplay leaves it paused). `finished` fires at
  the end unless looping (`ended` would clash with the DOM event: `@angular-eslint/no-output-native`).
- In the viewer: deferred (`@defer (on immediate)`, [bundle-size](../development/bundle-size.md)), reached as
  `viewChild<AudioPlayerComponent>('audioPlayer')`; its `handleKey` runs where the video's would; its `menuEntries()`
  (Play, Speed ▸, Loop, Mute) come first in the viewer's menu, and a right click on the stage opens that menu for audio
  too (`ShownFileMenu.stageTarget`).
- **Play next** (only with `listed`, the viewer; decision D2 of 2026-12-03): on by default, `sfe.player.playNext`
  ('0' = off). `playsNext()` = listed, on and not looping; at `finished` the viewer's `playAudio(1, true)` asks
  `ViewerSteps.target(1, kind audio)`, which skips other files and loads further pages as → does. Nothing after the
  last one: it stays.
- **Media Session** (`media-session.ts`, `MediaSessionLink`): taken when the player starts playing (`updatePlayState`
  sees paused → playing), released on destroy; title = the name (`MediaMetadata` where it exists), play / pause /
  seek back and forward (`seekOffset` or the step) / seekto, previous / next track (`skip` output → the viewer's
  `playAudio(step)`) only with `listed`. Position given on each time update (`setPositionState`, guarded). An action
  the browser doesn't know throws in `setActionHandler`: skipped. jsdom has none: the spec defines
  `navigator.mediaSession`. Checked by hand on a phone's lock screen (no automated browser shows it).
- **Music player** ([mini-player](mini-player.md)): the same component, one per track, with `queued` (the system's
  previous/next emit `skip`, no Loop button: Repeat is the queue's), `startAt`, `autoplay` and `sound` (volume, mute
  and speed carried from track to track, `audio-sound.ts`). In the viewer (`listed`) a button and a menu entry **Keep
  playing while you browse** (`HandOver`) give the file to the music player at the same second and close the viewer.
- Loop's first state is the `player.loop` setting ("Loop videos"), as for videos; its hint says it covers audio.
- e2e: Playwright's WebKit on Windows plays neither MP3 nor WAV (the viewer says it can't play them): the specs skip
  there, as the video ones do for WebM. The samples are the docs library's `Music/` (95 s MP3, two short WAVs).

# Video player (viewer and player page)

Code: `src/app/player/` (`VideoPlayerComponent`, `PlayerPageComponent` `player?path=&t=`, `frame-capture.ts`: Save this
frame, after the canvas probe of [picture-editor](picture-editor.md)), `src/app/library/viewer/`.
Streams: [video-streams.md](video-streams.md).

- `VideoPlayerComponent` is shared by the viewer and the player page; the seek icons get the step
  (`config.seekSeconds`) overlaid; the viewer gives each item its own elements (`@for` over a one-item list tracked by
  path).
- Its texts are in `player-texts.ts` (`playerTexts`: a short name per control for `aria-label` and its menu entry, a
  hint sentence with the key for `title`; `videoLinkTexts`: the links the viewer's and the player page's menus share).
  On/off buttons (Loop, Cinema mode: `aria-pressed`) keep one name; only their hint follows the state.
- The video's shape (`player-shape.ts`, `PlayerShape`): the index's width and height, else the first size read; the
  host gets `.shaped` and `--video-w`/`--video-h`, and `player.css` sizes the video from them, so a tall video isn't a
  small black box while it loads, nor after a jump.
- Player size: `VideoPlayerComponent.minWidth` (the controls that stay: play, mute, fullscreen, the "⋯", the
  position) → host `--player-min-width`; the video's `min-width: min(var(--player-min-width), 100cqw)` against
  `.viewer-stage` (`container-type: size`): a `100%` there resolved against the player, which the video itself sizes,
  and capped it at ~320 px.
- `.player-row` is an overflow row (`sfeOverflowRow`, [overflow-menus](overflow-menus.md)): one
  line; the time is two items, the position (stays) and `.player-time-length` (priority -1, no menu entry: leaves
  first, alone, without showing the "⋯"); then Cinema, Save frame, Loop, Convert, Speed, Forward, Back leave from the
  right into the "⋯" (`more` entries: Loop and Cinema `checked`, Speed a submenu). Play, Mute, Fullscreen stay. The
  buttons after the time are pushed right by `margin-right: auto` on the last part of the time shown (margins aren't
  measured; a `flex: 1` spacer would be). The right-click menu (`menuEntries()`) is unchanged.
- Heights in the viewer use `100cqh` (the stage), not `100dvh - 90px`: the title bar grows with tags, and a full-height
  video (cinema mode) then overflowed the dialog, which showed a scrollbar.
- Cinema mode (`cinemaButton`, viewer only, `sfe.player.cinema`) = host class `cinema`,
  `.viewer-stage:has(> .player.cinema)`.
- Fullscreen on a coarse pointer with a wide video (`videoWidth > videoHeight`) calls
  `screen.orientation.lock('landscape')` after `requestFullscreen` (`turnToLandscape`); `unlock` when fullscreen ends
  and on destroy. Browsers only lock in fullscreen (Android Chrome); elsewhere `lock` is missing or rejects, ignored.
  The lock is held: Chrome let the screen turn upright again after a seek on the time bar (likely its own media
  orientation handling when the video loads again), so it locks again on `loadedmetadata` in fullscreen and on a
  `screen.orientation` `change` to portrait (`keepLandscape`, removed when fullscreen ends).
  The iPhone path (`webkitEnterFullscreen`) turns by itself.
- The player page stays dark ([theme.md](theme.md)) and opts out of the scrollbar gutter.
- Chapters, sound tracks and subtitles: [video-tracks](video-tracks.md); markers and the A-B loop:
  [video-markers](video-markers.md) (`PlayerTracks` owns both, made in the component's injection context). The speed
  button is `PlayerSpeed`; the picture's click, double click and context menu handlers are `PlayerGestures`'.
- Tests stub `HTMLMediaElement` ([testing-client.md](../development/testing-client.md)).

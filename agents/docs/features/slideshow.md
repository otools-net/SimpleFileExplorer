# Slideshow

Code: `library/viewer/slideshow/` (`ViewerSlideshow` eager; `SlideshowComponent`, `Slideshow`, `SlideshowOrder`,
`ScreenWakeLock`, `CrossFade`, `PicturePreload`, `SlideshowSettings` in a deferred chunk), `viewer-keydown.ts`,
`viewer-menu.ts` (`slideshowEntry`), `folder-menu.ts` (`slideshowEntry`), `styles/slideshow.css`, the video player's
`finished` output. Tests: `slideshow/slideshow.spec.ts` (fake timers), `viewer-slideshow.spec.ts`, e2e
`slideshow.spec.ts`. User docs: `docs/user-guide/viewer.md#slideshow`. Epic step QW1 (2026-12), built from behaviour
only ([clean-room](../development/clean-room.md)).

- Started by P (`runViewerKey`), the viewer's ⋮ (`slideshow` entry, "Stop the slideshow" while on) or the folder's
  menu (`FolderMenu`, offered when a loaded item is a picture; `dialogs.viewer()?.slideshow.start()`). Start: the file
  shown if the slideshow shows it, else the next one (`ViewerSteps.target`), else the first loaded, loading pages until
  one has a picture (`ViewerSlideshow.firstLoaded`).
- What it shows (`slideshowAccepts`): builtin `image` views; `video` only with Videos on (`sfe.slideshow.videos`, off
  by default). Audio and documents are skipped; a file reached by a swipe or the viewer's arrows is still timed.
- Only `ViewerSlideshow` (~1.3 kB) and `slideshow-items.ts` are in the first download; the component is
  `@defer (on immediate)` inside `@if (slideshow.on())`, reached by its template name (`#slideshowView`), as the
  audio player ([bundle-size](../development/bundle-size.md)).
- Timer (`Slideshow.shown`): the component's `effect` on the item shown, `unsupported`, interval and videos calls it,
  so any way of changing the file restarts the interval. A video with Videos on waits for the player's `finished`
  (new output, not emitted while looping; the viewer passes `loop=false` during a slideshow); one the browser can't
  play is timed as a picture. `stepping` counts steps so a step that waited for a page doesn't land after a newer one.
- End of the listing (decision): it loops to the first loaded picture (the first page stays loaded). One picture
  alone stays, timed again.
- Shuffle: a random accepted item of `store.items()` (no full list on the client), picked ahead (`peek`) so it can be
  preloaded; ← pops a history of 100. Order mode peeks the next loaded one; a page load happens only at the step.
- Keys while on (`ViewerKeydown`, before the "focused button" rule, not inside `.slideshow`): Space pauses (also on
  the Tags or ⋮ button that `showModal` focused: the first screenshot run opened the tags dialog), ←/→ step, Esc and
  P stop. The viewer stays open; closing the viewer stops it (`onClose`).
- A click or tap on the stage (not `.player`, buttons, links) toggles pause: a stage `click` listener. Zoom is off
  while on (`PictureZoomHost.showsPicture` false: no zoom on press, no pinch).
- Pause also pauses the video shown; play resumes it (or steps on if it had ended).
- Bar: `ControlsVisibility` of the player (hides after 2.5 s while playing, stays while paused); hidden bar also hides
  the title bar and the side arrows (`:has` in `slideshow.css`) and the mouse cursor. At the top of the stage: a
  video's own controls are at the bottom.
- Full screen: `requestFullscreen` on the viewer's `<dialog>`; exited when the slideshow ends. No button where
  `document.fullscreenEnabled` is false (iPhone).
- Wake lock (`ScreenWakeLock`): asked while playing, released on pause and stop; the browser drops it when the tab
  hides (its `release` event clears the sentinel) and it is asked again on `visibilitychange` to visible. Missing API
  or a refusal: ignored.
- Cross-fade (`CrossFade.leave`): a clone of the stage's `<img>` laid `position: fixed` on its box, appended to the
  dialog, faded by the Web Animations API, removed on finish; only on the slideshow's own steps; none with
  `prefers-reduced-motion` or without `Element.animate` (jsdom).
- Preload (`PicturePreload`): `ViewerLinks.pictureLoads` gives the thumbnail (large images) and the versioned file,
  the same addresses as the viewer's `<img>`; never cancelled (it may be the picture the viewer is loading).
- e2e: `page.clock.install()` then `runFor` passes the interval. Each file shown records a recent file: the 8 tests at
  once on one account made `RecentFileService.RecordAsync` throw `DbUpdateConcurrencyException` (500), a server race;
  the spec allows that URL until it is fixed.

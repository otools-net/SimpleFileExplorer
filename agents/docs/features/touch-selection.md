# Selecting a run with a finger (long press then slide)

Code: `library/items/touch-run.ts` (`TouchRun`), attached by `ListingComponent` (lazy, `selection-gestures.ts`);
`ListingSelection.paint`/`shown`; `edgeSpeed` from `rubber-band.ts`. Tests: `touch-run.spec.ts`, e2e
`selection.spec.ts` ("a long press then a slide", `holdAndSlide` in `fixtures/touch.ts`). User docs:
`docs/user-guide/managing-files.md` (On phones).

- Starts from the long press the listing already handles ([selection-and-keys](selection-and-keys.md): the item's
  `touch` toggles it): a document `contextmenu` listener (bubble phase, after the item's) starts a run when the event
  is a touch one, its default prevented, on an item of this listing, **and the selection object changed since the
  finger went down** (a long press that opened a menu instead starts nothing).
- The run takes the held item's new state: sliding over items selects them, or deselects them when the held item
  was deselected; the rest of the selection (from before) is kept. Range = `picked.shown()` order (folders, then files
  with a stack once), from the held item to the one under the finger; sliding back shrinks it.
- `touchmove` (document, `passive: false`) is `preventDefault`ed while a run is on: the page doesn't scroll under the
  finger. Near the top or bottom edge (`edgeSpeed`), a rAF loop scrolls and keeps reaching.
- The item under the finger is found with `elementsFromPoint` (the first `[data-path]` of this listing), so the
  selection bar and the sticky bars over the edges don't stop the run.
- A link held then slid could start Android's drag: `dragstart` is cancelled during a run; the click a browser may
  send after the lift is swallowed (600 ms).
- iOS: `TouchHold` sends the long press's `contextmenu` itself, so the run starts the same way (not covered by e2e:
  WebKit in Playwright has no touch moves; check on a real iPhone).
- e2e trap: in `landscape` (800×360) a grid tile is taller than the screen, so the test slides to the bottom edge and
  holds (auto-scroll) instead of to a tile on screen.

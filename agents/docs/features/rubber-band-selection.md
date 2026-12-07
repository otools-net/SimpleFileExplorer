# Rectangle (rubber-band) selection

Code: `library/items/rubber-band.ts` (`RubberBand`, `edgeSpeed`), attached by `ListingComponent` through
`selection-gestures.ts` (a lazy chunk fetched after the listing's first render, with `TouchRun`: 5.6 kB out of the
first download); `ListingSelection.paint`/`shown` (`listing-selection.ts`; `ListingStore.picked` is public for it);
`styles/selection.css` (`.rubber-band`, `.rubber-banding`). Tests: `rubber-band.spec.ts` (unit and e2e
`specs/rubber-band.spec.ts`, `@desktop-only`). User docs: `docs/user-guide/tags.md` (Several files at once).

- Mouse only (`pointerType === 'mouse'`, main button) and only on the listing's empty space: the target itself must be
  `main.page`, `sfe-listing`, `.content`, `.files` or `.folders` (`EMPTY_SPACE`). An item, a text or a control never
  starts it, so dragging items (native drag and drop of their links) and selecting text keep working.
- The armed press's `mousedown` is `preventDefault`ed: no text selection, the focus stays. The rectangle shows after
  5 px; a click without moving changes nothing.
- Without a modifier the rectangle's items replace the selection; with Shift, Ctrl or ⌘ they are added. Esc while
  drawing puts back the selection from before the press (capture listener, before the page's own Esc clears it).
- Item boxes are measured once in page coordinates (`getBoundingClientRect` + scroll) and again only when
  `store.items()` changes (a page loaded during the auto-scroll): no layout reads per move proportional to the folder.
- Auto-scroll: within 56 px of the bottom of the window or of the sticky top bar, up to 28 px per frame, a rAF loop
  while the pointer stays there. Infinite pages load as usual (the sentinel's observer).
- The click the browser sends after a drawn release is swallowed; `.rubber-banding .item { pointer-events: none }`
  keeps hover effects (and the tiles' lift) still meanwhile.
- Not in the timeline (virtual: its cells leave the DOM when scrolled away); not on touch (see the long-press run in
  [touch-selection](touch-selection.md)).

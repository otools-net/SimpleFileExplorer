# Pairs and stacks (one tile for several files)

Code: client only, `src/Sfe.Web/src/app/library/stacks/` (`stack-rules.ts`: `findStacks`, `foldStacks`,
`withStackParts`; `listing-stacks.ts`: `ListingStacks`, the store's `stacks`; `stack-mark.component.ts`;
`stack-parts.component.ts`, the viewer's buttons; `motion-hover.ts`), `ListingStore.selectedItems`,
`ListingSelection`, `ItemMenu.entries`, `ItemCommands.onStack` + `files/commands/stack-titles.ts`,
`OpeningCommands.single`, `ItemDrops.start`, `LibraryPageKeys.focusedFiles`, `ViewerSteps`, `ViewerSlideshow`,
`AnimatedHoverService.attach`, `FolderMenu.stacksEntry`. Samples: `tests/samples/formats/IMG_0001.*` (DNG + JPG),
`IMG_0002.*` (HEIC + MOV, an MP4 under the iPhone's name) from `make-formats.mjs`. Tests: `stack-rules.spec.ts`,
`listing-stacks.spec.ts`, `motion-hover.spec.ts`, e2e `stacks.spec.ts`. Docs: `docs/user-guide/picture-formats.md`
(Pairs and bursts), `viewer.md#stacks`. Epic step B7.3 (2026-12).

## Rules (names only, among the files loaded)

- **Pair**: same folder, same name before the last extension, any case. Cover = the first of `jpg jpeg heic heif hif`
  that is there (kind `image`); parts = cover + every RAW (`cr2 cr3 nef arw dng raf`) + a `.mov` of kind `video`
  whose duration is unknown or ≤ 10 s (Live Photo, `kind: 'live'`, `motion`). Nothing without a RAW or a MOV
  (`a.jpg` + `a.xmp` stay apart; `a.png` is no cover).
- **Burst**: images matching `/^(.*?)_?BURST(\d+)/i`; ≥ 14 digits (Google: a start time shared by pictures whose prefix
  varies) → key = the digits, fewer (a numbered burst) → key = the prefix. Cover = a name with `_COVER`, else the
  first listed. Pairs are found first; their files never join a burst. Samsung/iPhone bursts can't be told by name
  (iPhone keeps the burst id in EXIF): left out.
- Files being written (`.sfe-partial`) never stack.

## Where it applies

- `ListingStacks.found` = `findStacks(store.files())`, recomputed as pages come (O(n) over the loaded files, client
  side: no request, no index change, no migration). `shown` = found while `on` (per browser, `sfe.stacks` = `off`),
  none in the **timeline** (its cells come from per-month counts: grouping would disagree with them) and the
  **search everywhere** (`EverywhereComponent`, its own lists). Search results group like folders (parents compared).
- `foldStacks`: a stack is drawn once **where its first loaded file is**, as its cover. A pair split by a page
  shows its first file alone until the next page comes; the tile then keeps its place and shows the cover. With a
  sort that puts the parts far apart (size), they join once both are loaded.
- `ListingStore.viewable` and `ViewerSteps.nearest` use the folded files: the viewer steps over a stack once
  (`tile()` maps a shown part back to its cover's place); `StackPartsComponent` (deferred in the viewer) shows one
  button per part (`open(part)`). The slideshow takes the folded files too.

## Acting on a stack: all its files

- Selection: `ListingSelection.select` adds/removes every part (ranges run over the shown order, then expand);
  `selectedItems()` expands the selection again through the current stacks (a part that joined after the cover was
  selected is included). The selection bar's count therefore counts files ("2 selected").
- Item menu without a selection: `targets = stacks.withParts([item])`, `scope.stack` set: the opening commands still
  apply (to the cover), the others see several targets (Rename → the batch rename, Download → a zip, Delete → the
  dialog listing both names); `stackTitle` replaces their hints ("the 2 files of this stack"), the phone sheet's title
  says "(a stack of 2 files)". Drags, Ctrl+C/X, Delete and F2 on a focused stack take all its files.
- Quick links, Properties and the details panel use the cover only.

## Live Photo motion

- `AnimatedHoverService.attach` plays the stack's `motion` instead of an animated image (same `HoverPlayer`, same
  gestures, same switch `Thumbnails:AnimatedHover`); `playMotion` makes a muted, looping `<video>` only on hover
  (nothing fetched before), shown on `canplay`, removed (src emptied) on leave, dropped on `error` (a codec the
  browser lacks: the picture stays). The raw file is served as it is (HEVC MOVs play where the browser has HEVC).

## Bundle

- +8 kB raw in the first download (931.7 → 939.8 kB, 2026-12-06): the rules, the store part, the mark, the motion
  hover, the menus' hints; the viewer's buttons are deferred (`@defer (on immediate)`).

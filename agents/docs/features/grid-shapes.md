# Grid shapes: justified rows or squares

Code: `styles/files/grid.css`, `items/file-tile.component.ts` (`ratio`), `items/previews.service.ts` (`shapeOf`,
`ratioGuess`), `items/tile-size.ts` (`TileShape`), `items/listing.component.html` (`.squares`). Tests:
`listing.component.spec.ts` ("grid shapes"). User docs: `docs/user-guide/browsing.md` (Tile size).

- Justified rows (the default, older than E5.2): a flex row with wrap; each tile
  `flex: <ratio> 1 <ratio × row height>`, so a row's tiles share one height and fill the width; `::after` with a
  huge grow keeps the last row natural. Pure CSS per tile: works with infinite pages (new tiles only reflow the rows
  after them) and needs no layout pass.
- A tile's `--ratio`: learned from its loaded preview, else `Files.Width/Height` from the listing (`shapeOf`,
  [resolution](resolution.md): already in browse and search answers, no API change), else none: the tile takes
  `--ratio-guess`, the geometric mean of the known shapes. E5.2's "unknown sizes as squares" was **not** taken: the
  guess keeps placeholders (documents, audio) as large as their neighbours, as `grid.css` explains.
- Squares (`sfe.tileShape = squares`, the ⋮/top-bar button next to the slider, grid view only): a CSS grid of
  `minmax(--tile-side, 1fr)` columns, previews `aspect-ratio: 1` with `object-fit: cover`, no `min-width`.
- Keyboard: `listing-keys.ts` finds the next row's item by `getBoundingClientRect`, so both shapes navigate right.
- The timeline's cells are always squares (laid out in code, virtual); only the slider applies there.

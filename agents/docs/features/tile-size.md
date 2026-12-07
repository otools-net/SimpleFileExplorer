# Tile size slider

Code: `library/items/tile-size.ts` (`TileSize`), `items/tile-size.component.ts`, `styles/top-bar/tile-size.css`;
used by `styles/files/grid.css`, `styles/folders/folders.css`, `timeline/timeline-layout.ts` (`cellSide`). Tests:
`tile-size.spec.ts`, `timeline-layout.spec.ts`. User docs: `docs/user-guide/browsing.md` (Tile size).

- One size for every grid view (grid, folder cards, timeline cells), in percent of the usual size (60–200, step 10),
  kept per browser in `sfe.tileSize` (out-of-range values are clamped on read).
- `TileSize` sets `--tile-scale` (a factor) on `<html>` in an effect: CSS multiplies `--tile-side` (200 px, 120 px on
  phones) and the folder cards' column minimum by it; the timeline (virtual, laid out in code) asks for cells of
  `cellSide(phone, scale)` pixels.
- Tiles keep their `min-width: 116px` (room for their buttons), so the smallest size packs fewer portrait tiles than
  the factor alone would.
- The slider shows in the top bar for the grid and timeline views only, from 1001 px wide; below, it is the first
  row of the ⋮ menu (`.in-menu`, both rendered, CSS picks one).

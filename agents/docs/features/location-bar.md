# Compact location bar

Code: `src/app/library/location/` (`LocationStripComponent`, `LocationComponent`, `LocationLinks`,
`nav[sfeFolderNav]`), `src/app/library/scan/` (`ScanPanelComponent`).

- `LocationStripComponent` (before `section[sfeLocation]` in `.page`) is `position: sticky` with height 0, its bar
  absolute, so showing it moves nothing; shown while `LocationLinks.headHidden` (set by an `IntersectionObserver` on
  `.location-head` in `LocationComponent`).
- `LocationLinks` holds the crumbs and folder links for both, `nav[sfeFolderNav]` draws the buttons.
- It sticks below the scan panel: `keepListingInPlace` (`scan/scan-panel-place.ts`) writes the panel's height to
  `--scan-panel-h` on `<html>` (0 while hidden).
- The scan panel is in the page's flow: coming in or growing (a scan found by the 30 s poll, or its status read after
  the listing), it would push the listing down under a finger. The page scrolls by as much, unless the listing didn't
  move (Chrome's scroll anchoring once scrolled), right after Angular draws the panel (`afterRenderEffect` on the
  scan's status) and on a ResizeObserver of the panel and `body` (where the listing was). The observer alone came a
  frame late: animation-frame callbacks and a tap saw the listing moved (e2e `listing.spec.ts`).
- After the path, two controls only (2026-12-23): `.location-more` ("⋯", every width) opens the folder's menu,
  `FolderMenu.target()`, the same as a right click on the listing (tags, quick link, copy path…); `.location-new`
  ("+ New", hidden in searches and where nothing can be made) opens `FolderMenu.newTarget()` (new folder, new file,
  uploads; greyed by `onDisk`). Its label hides ≤ 640 px. The sort is one `.sort-button` (`SortMenu`).

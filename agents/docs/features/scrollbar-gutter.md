# Scrollbar gutter

Code: `src/Sfe.Web/src/styles/base/page.css`.

- `html { scrollbar-gutter: stable }`: the grid's justified rows are taller on a wider page, so a listing overflowing
  by a few px only at full width kept a scrollbar it didn't need (the sidebar is exactly `100dvh` tall).
- The player page opts out.
- Headless shots hide scrollbars: `launch({ scrollbars: true })` ([visual-check.md](../environment/visual-check.md)).
- A `position: fixed` box (an open modal `<dialog>` too) stops short of the scrollbar and of the room kept for it:
  while a phone's bottom sheet is open (item menu ≤ 640px, `dialog.sheet` ≤ 760px), `base/page.css` takes both away
  (`html:has(...) { overflow: hidden; scrollbar-gutter: auto }`). A new bottom sheet goes in that rule.
- The viewer (`dialog.viewer`, full screen) does the same **at every width**: without it a strip of the page's
  scrollbar, or the gutter's empty room, showed beside it. Check: `agents/tools/visual-check/viewer-scrollbar.mjs`.
- That rule also pads the page with `--scrollbar-w` (`core/browser/scrollbar-width.ts`, measured on a probe by `App`):
  without it the page widens, names wrap less, the page gets shorter, the scroll position is clamped and that scroll
  closes the item menu. Check: `agents/tools/visual-check/phone-sheets.mjs`.

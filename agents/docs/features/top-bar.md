# The top bar and the quiet layout

Code: `library/topbar/topbar.component.*`, `view-menu.component.ts` (`ViewMenuComponent`), `search-options.ts`,
`popovers.service.ts` (`Popover` 'menu' | 'notifications' | 'view'); `library/location/sort-menu.ts`,
`location.component.html`; styles `top-bar/view-panel.css`, `location.css`, `selection.css`, `tag-sidebar.css`.
Tests: `view-menu.spec.ts`, `search-options.spec.ts`, `topbar.spec.ts` (LocationComponent), e2e `listing.spec.ts`,
`tile-size.spec.ts`, `details-panel.spec.ts`, `timeline.spec.ts`. User docs: `docs/user-guide/browsing.md` (Layouts).

- Direction "A, Quiet" (owner, 2026-12-23): each surface shows a few controls, the rest one click away in a menu or a
  panel. Top bar: sidebar toggle, brand, search, **View ▾**, bell, ⋮. Folder header: path, ⋯, **+ New**. Sort: one
  button. Selection: an accent pill. Sidebar foot: Tags and Trash rows, then a thin storage line. A new control
  goes into one of these menus before it gets a button of its own.
- View panel: a `.popover` (`#view-panel`, role dialog) under `.view-button`: layouts (`.view-layout[data-view]`,
  `aria-pressed`, keeps the panel open), `sfe-tile-size.in-panel` (grid and timeline), the details switch
  (`input.details-toggle[role=switch]`, where `DetailsPanel.available()`). Esc closes it and focuses the button; a
  press outside closes it (`TopbarComponent.closePopovers`). ≤ 760 px: icon only, the panel `position: fixed`.
- Search options, folder ⋯, + New and sort open the one app menu (`ContextMenu.toggle`), so keys, phones' sheets
  and greyed entries work as everywhere ([context-menu](context-menu.md)).
- e2e: entries are found by `[role="menu"] [data-entry="<id>"]` (`searchFilters`, `explainSearch`, `saveSearch`,
  `searchSyntax`, `sort-<field>`, `ascending`, `descending`, `keepOrder`, `newFolder`, `upload`…).

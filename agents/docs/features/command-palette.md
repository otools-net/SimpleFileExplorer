# Keys, the shortcut sheet and the command palette

Code: `src/Sfe.Web/src/app/keys/` (`key-binding.ts`: `KeyBinding`, `pressed`, `isKeyOf`; `global-keys.ts`;
`shortcuts.service.ts`: `?` and Ctrl+K; `sheet/`; `palette/`), the area registries `library/listing-key-bindings.ts`,
`library/viewer/viewer-key-bindings.ts`, `library/timeline/timeline-key-bindings.ts`, `library/viewer/slideshow/slideshow-key-bindings.ts`,
`player/player-key-bindings.ts` (`PLAYER_KEYS`, `AUDIO_KEYS`), `player/mini/mini-player-key-bindings.ts`, `editor/editor-key-bindings.ts`,
`formats/text/text-key-bindings.ts`, `formats/reading/reading-key-bindings.ts`; `App` (the `@defer`), the ⋮ menu's
`library/topbar/shortcut-entry.directive.ts`; styles `styles/keys.css`. Tests: `keys/**/*.spec.ts`, e2e
`command-palette.spec.ts`. User docs: `docs/user-guide/keyboard.md` (images `keyboard-shortcuts.png`,
`command-palette.png`: scene `keyboard`). QW6 of the 2026-12 epic.

## Key registries

- One registry per area (`as const satisfies KeyRegistry`): binding name → `{ keys, mod?, alt?, shift?, or?, shown?,
  listedOnly? }`. `keys` are `KeyboardEvent.key` in lower case. **Ctrl (⌘) and Alt are refused unless the chord says
  `true` (held) or `'any'`; Shift is free unless it says `true`/`false`** (it types `?`; `Z` is `z`). `mod` is Ctrl
  *or* ⌘ on every platform, as the handlers always had it.
- Handlers call `pressed(event, AREA_KEYS.x)`; `runPlayerKey` gets a lower-cased key from its callers (which refuse
  Ctrl/⌘/Alt) and uses `isKeyOf`. A new key is a binding first, then the handler, then its label in
  `sheet/key-sheet-texts.ts` (a `Record` of the registry's names: a missing label is a build error).
- `key-registry.spec.ts`: presses every key × 16 modifier mixes on the pure handlers (viewer, players, picture editor,
  text size) with actions that allow everything, and fails on a press handled that no binding declares (and on a
  binding never handled); handlers that need a page (`LibraryPageKeys`, `ViewerItemKeys`, `FileMarks.runKey`, the
  slideshow, text session/view, `App`, `ContextMenu.fromKey`, the palette) are checked by source: no `key === '…'`
  nor `case '…':` left in them.
- `listedOnly`: shown in the sheet and docs, handled by the browser or CodeMirror (Enter on an item's link, F3).
- Areas not in a registry yet: the document views' own keys (PDF, EPUB, CSV, JSON, Markdown, subtitles find), the
  admin chips' arrows, the sidebar's and notifications' Esc.

## Shortcut sheet (`?`)

- `Shortcuts.run` (from `App`'s `document:keydown`, before the listing page's handler): `?` outside text fields,
  contenteditable and `.cm-editor`; opens in the viewer and editors too (a second modal dialog on top).
- The sheet finds the areas shown **from the DOM** (`sheet-areas.ts`: `sfe-image-editor dialog[open]`,
  `sfe-slideshow`, `sfe-video-player`, `sfe-audio-player`, `sfe-text-view`, `sfe-viewer dialog[open]`,
  `sfe-library-page`, not inside a closed dialog): no registration code in the big eager components (viewer and video
  player are at 399 lines). The editor hides every other area; the viewer hides the listing.
- `?` was the listing's search-syntax key until 2.1: the sheet's **Search syntax** button (listing only) and the search
  box's **?** open it now.
- Keys written for the platform (`key-text.ts`: Ctrl+Shift+S, or ⌘⇧S on a Mac). The docs tables are written from the
  same rows: `keyboard-docs.spec.ts` fails when `docs/user-guide/keyboard.md` differs between `<!-- keys: area -->`
  markers; `SFE_KEYS_DOCS=write npm test -- --include src/app/keys/sheet/keyboard-docs.spec.ts` writes them.

## Command palette (Ctrl+K)

- Ctrl+K on Windows/Linux, ⌘K on a Mac (`isMac()`; Ctrl+K on a Mac is the text fields' "delete to the end of the
  line", left alone). Not inside `textarea`, contenteditable or `.cm-editor` (CodeMirror binds Ctrl-k on Macs,
  Shift-Mod-k everywhere), nor while any `dialog[open]` (viewer, editors, sheets): the browser keeps its Ctrl+K there.
  A one-line field (the search box) gives it to SFE. `preventDefault` only when the palette opens.
- Lines, in order (`PALETTE_LIMITS`): quick links incl. saved searches (8), folders of the recent files (5, from
  `api/me/recent-files`, right `account.recentFiles`), **folders found** (8), actions (12), administration (5), then
  "Search for “…”" (the folder listed, `store.navigate({ q })`). Matching as `admin-search` (every word, accents
  folded), labels first.
- Folders found: the search API finds files only, so the palette asks `GET search` with `*words` (the path syntax),
  `limit` 100, sort by path, 250 ms after the last letter (aborted on the next), and keeps for each file the highest
  folder whose path holds every word (`foldersOf`). Only folders with indexed files below them are found; a query with
  the search's own syntax (`:`, quotes, commas, `*`, a leading `-`) asks nothing. No new search term (another agent
  owned them).
- Actions: on the listing page, `ItemMenu.entries(selected[0])` when items are selected (it acts on the whole
  selection), else `FolderMenu.entries()`; elsewhere `ContextMenu.page()?.entries()`. Greyed entries are left out,
  submenus flattened ("Archive › Compress…"), `href` + `newTab` entries open a tab. Computed once when it opens.
- Administration: `searchAdmin` over `visibleSections` and the wizards the session may open, settings left out (a
  setting needs the admin page's reveal).
- Running a line closes the dialog first (a dialog it opens then is the only modal), then runs it.
- Phones: **Command palette…** and **Keyboard shortcuts** in the ⋮ menu; the palette sits at the top, full width.

## Bundle

- Sheet and palette are one `@defer (when shortcuts.warm() || …)` chunk in `App`: `warm` turns true 3 s after the
  start, so the first Ctrl+K opens at once (`prefetch on idle` brought 2.5 kB of Angular's idle trigger into the first
  download; `prefetch when warm()` beside the main `when` drew Angular's warning NG8021). Keys typed before the box has the focus go to the page: the e2e waits for the focus. Their
  CSS (`styles/keys.css`) is the components' `styleUrl` with `ViewEncapsulation.None` (global class names as usual,
  but not in `styles.css`, so not in the first download).
- First download (2026-12-05, built in this checkout, raw): base 1,066,218 B; the registries' refactor +2.1 kB; the
  sheet and palette triggers, the ⋮ entries and the icon +6.6 kB (≈3.5 kB of code, the rest esbuild splitting main's
  modules that the new lazy chunk shares into more small chunks: 25 → 39 initial files). Gzip of the whole: +3.5 kB.

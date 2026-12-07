# Bundle size (the client's initial download)

Code: `src/Sfe.Web/angular.json` (`budgets`, `styles`), `app/app.routes.ts`, `app/library/library-page.component.ts`,
`app/library/listing-dialogs.component.ts`, `app/core/browser/lazy-styles.ts`. Tools:
[agents/tools/bundle-size/](../../tools/bundle-size/README.md).

- The **initial** budget in `angular.json` warns just above the size the app has (980 kB, error at 1.1 MB): a warning
  means something new went into the first download. Find what with the tools, move it out, or raise the budget on
  purpose (say so in the commit).
- Sizes on 2026-11-26: 944 kB raw, 231 kB gzipped (from 1.08 MB / 253 kB). 2026-11-27: 971 kB after the read-only
  marks (release 2.0 step 4.6: Access section, lock marks, their CSS), 974.5 kB with the help (5.1: `help.css`, the
  menu entry); warning raised from 960 to 980 kB then. The help page itself and the Markdown renderer are lazy: the
  Api imports `help/help-files.ts` only (importing `help-links.ts` brought 324 kB of markdown-it and DOMPurify).
- 2026-12-06: 952 kB raw, 242 kB gzipped, 33 initial files (from 1.08 MB / 271 kB / 39: each feature of the 2026-12
  epic had added a few kB, 1.04 MB before it). About 380 kB is Angular (core, router, common, platform-browser) and
  rxjs, 145 kB the global CSS, 43 kB intl-messageformat and its parsers (`core/i18n/icu.ts`), the rest the listing
  page and the viewer. What grew between two commits: `compare.mjs` ([tools](../../tools/bundle-size/README.md)).
  The warning stays at 980 kB: ~28 kB of room for the epic's features left, a warning again means look.
- 2026-12-06, later: 979.5 kB / 251 kB after the details panel (+3 kB), HEIC/RAW (+3) and the watched state (+8: tile
  marks, `PlaybackMarks`, the menu command); the ⋮ menu's entries (-29 kB) and the search explanation (-23 kB) then
  deferred: **926.9 kB raw, 238.8 kB gzipped**, 37 initial files (`main` 273 kB, `styles` 148 kB). ~53 kB of room
  under the 980 kB warning.
- 2026-12-06 (B7.3, pairs and stacks): 931.7 → 939.8 kB raw (rules, store part, mark, motion hover, menu hints; the
  viewer's stack buttons deferred). B7.4 (office previews): +0.6 kB (two format entries, `office-files.ts`);
  docx-preview and jszip in their own chunks (76 kB + jszip), fetched when a Word document is first shown.
- 2026-12-07 (C2.2–C2.3, music player and playlists): 941.9 → 946.1 kB raw (`MiniPlayerShell`, the menu entries
  and their texts, `isPlayable` in a file of its own, the playlist format's entry, one icon); the player, its queue
  and the playlist view are lazy chunks ([mini-player](../features/mini-player.md)).
- 2026-12-07 (D1, search suggestions and filter panel): 952.6 → 959.2 kB raw: 4.2 kB of script (the suggestion
  list's template and keys, `SearchBoxSuggestions`, the funnel icon) and 2.4 kB of CSS (`top-bar/search-filters.css`,
  the panel's rules too: a candidate for a style bundle linked later); `search-suggest.ts` is loaded by `import()` on the first
  keystroke, the filter panel is deferred in the search box ([search-filters](../features/search-filters.md)).
- 2026-12-07 (B7.4b, spreadsheets): first download 961.9 kB raw / 248.6 kB gzipped with the format's entry;
  SheetJS (`xlsx`) is a chunk of its own, 500 kB raw / 135 kB gzipped, fetched when a spreadsheet is first shown
  ([office-previews](../features/office-previews.md)).
- 2026-12-07 (B7.5, 3D models): 962.2 kB raw / 248.7 kB gzipped with the format's entry (`model-files.ts`);
  three.js and its loaders are the `model-scene` chunk, 664 kB raw / 137 kB gzipped, fetched when a model is first
  shown ([model-viewer](../features/model-viewer.md)).
- 2026-12-07 (C3, video tracks, chapters and markers): 961.6 → 964.7 kB raw: 0.8 kB of script (the API's routes,
  the subtitles icon, the right) and ~2.3 kB of CSS (`video-player/seek-marks.css`, `markers.css`: the player's
  styles are global); the tracks, the subtitles (media-captions by `import()`) and the Markers panel are in the
  player's lazy chunk ([video-tracks](../features/video-tracks.md)).
- 2026-12-07 (after E13): 973.9 kB raw / 251.0 kB gzipped, 44 initial files, 6 kB under the warning. Grown since
  926.9 kB (2026-12-06): +43 kB of script (stacks 4.7, search box and suggestions 4.2, mini player 2.9 + 1.2, the
  listing's tiles and tile size 5.2, API 3.2, a kB or two each for collections, notices, marks, formats, the
  folder filter) and +9 kB of CSS (157 kB). Moved out: **@use-gesture** (~25 kB: the viewer's and the share
  viewer's pinch, `library/viewer/pinch-binding.ts`, `import()` when the stage first renders, so fetched right after
  the first render) and **the search everywhere** (`EverywhereComponent` and `everywhere-search.ts`, ~9 kB:
  `@defer (on immediate)` inside the listing's `@if (store.everywhere())`, fetched by the first search everywhere).
  **946.0 kB raw / 243.6 kB gzipped**, ~34 kB of room.
- Next candidates (not done): the video player's CSS (~10 kB, but the audio and mini players use its
  `player-button`, `player-toggle`, `resume-offer`, and `responsive.css` overrides it: a bundle linked by all three,
  each waiting for it); the notification centre's panel behind its bell (~5 kB, the menu's pattern); the icon
  sprite (26 kB of template code for 19 kB of SVG).
- **Style bundles linked later** (`"inject": false` in angular.json, not in `styles.css`): `reader.css` (27 kB: the
  text views of formats/ and the help) `editor.css` (9 kB: the picture editor) and `share.css` (2 kB: the page of a
  share link, linked by its route's guard), through `LazyStyles`. A view waits for its bundle before it shows
  (`FormatViewLoader`, `ViewPageComponent`, the help route's guard), so it never shows unstyled; the listing dialogs
  link the editor's. A bundle out of `styles.css` changes the cascade between equal
  selectors: linked after the page's styles it beats the partials that followed it, linked before them it loses to
  those that preceded it (`css-overlap.mjs reader first|last` lists the rules concerned). The reader's is linked
  before: linked after, its toolbars' items beat `overflow.css` (`.overflow-row > * { flex-shrink: 0 }`), shrank,
  and the overflow rows of the PDF, CSV, JSON and archive views looped ("ResizeObserver loop" errors in e2e on
  phones); its phone padding of `.viewer-stage.document` moved to `viewer.css`. The editor's is linked after (it
  restyles the viewer's bars). jsdom loads no style sheet: `testing/setup.ts` reports each link loaded.
- **Pages other than the listing** are routes with `loadComponent` (`/player` was eager until 2026-11-26).
- **Listing dialogs** are in `ListingDialogsComponent`, shown in `@defer (on immediate)` by the listing page: a chunk
  of their own fetched right after the first render. Callers open them with `dialogs.x()?.…` and menus read
  `Boolean(dialogs.x())` in `computed`s, so entries appear once the chunk has registered them.
- **Deferred in the listing page** (`@defer (on immediate)`, fetched right after the first render): the selection
  bar and the operations panel (with the uploads panel), shown only once something is selected or under way. The
  search syntax dialog is deferred in the search box (it registers in `Dialogs`; its ? button and the list of keys
  open `dialogs.searchHelp()`). The menus' texts about extracting are in `files/archives/extract-names.ts`:
  importing them from `extract.dialog.ts` brought the dialog and the folder browser (13 kB) back into the first
  download.
- `@defer` only splits components listed **directly** in the deferring component's `imports`: a spread of an array
  from another file (`...LISTING_DIALOGS`, as it was) leaves them in the initial bundle without a word. Wrap them in
  a component and defer that.
- **The audio player is deferred inside the viewer** (`@defer (on immediate)` in its `audio` case, 2026-12-03): ~12 kB
  fetched when an audio file is first shown. The viewer reaches it by its template name (`viewChild<…>('audioPlayer')`,
  a type-only use): `viewChild(AudioPlayerComponent)` would import the class and bring it back into the first
  download.
- **The video player is deferred inside the viewer** too (2026-12-06, ~38 kB with its menus and the overflow row's
  `@fluentui/priority-overflow`), reached by `viewChild<…>('videoPlayer')`; `player-trickplay.ts` and
  `shown-file-menu.ts` import its class as a type only. `ListingDialogsComponent` imports its chunk ahead, so the
  first video opened finds it loaded.
- **The viewer stays eager** (~40 kB; `@use-gesture` is loaded apart since 2026-12-07): a click on a file opens
  the viewer only if it is registered (`ItemActions.view`), else the browser follows the link to the raw file; the
  reveal of a file from a link (`ListingStore`) also opens it at once. Deferring it needs those paths to wait for it.
- **The ⋮ menu's entries are deferred** (2026-12-06, ~29 kB with the `admin-sections*.ts` they read to know whether
  to show Administration): `MainMenuComponent` keeps the button and its keep-alive dot, and shows
  `MainMenuListComponent` (`div[sfeMainMenuList]`, the `#menu` popover itself) in `@defer (on immediate)`.
- **The search explanation is deferred** (2026-12-06, ~23 kB): the location bar shows `SearchExplainComponent` in
  `@defer (on immediate)`; `SearchBoxState` (what the box holds, the panel open) is a file of its own that the search
  box reads. `searchName` (the wording proposed as the name of a saved or shared search) is loaded by `import()`
  when "Save this search…" or "Share the results…" runs (`saveSearch`, `ShareCommands.openSearch`): importing it
  brings the whole explanation back.
- Left for later, by size: intl-messageformat (43 kB, every `icu()` text is formatted synchronously: only a smaller
  formatter of our own would remove it).
- Not split, on purpose: the global CSS of the administration pages. `admin.css`, `access.css`, `tasks.css`,
  `settings.css` style classes the listing side uses too (`field-hint`, `settings-intro`, the `?` help, trickplay
  status); the clean ones (`logs.css`, `connections.css`, `access-tokens.css`) are ~8 kB.
- `@use-gesture/core/types` is in `allowedCommonJsDependencies`: an empty, types-only module that the build resolves
  to its CommonJS file.

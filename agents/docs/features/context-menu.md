# Context menu (every right click)

Code: `src/Sfe.Web/src/app/menus/context-menu.ts` (`ContextMenu`, `MenuTarget`, `MenuEntry`, `[sfeContextMenu]`,
`useContextMenu`, `sfe-context-menu` in `app.ts`), `files/commands/item-menu.ts` (`ItemMenu`: listed files and folders),
`library/folder-menu.ts` (`FolderMenu`: the folder listed or the search, folder links),
`files/commands/item-commands.ts` (`ItemCommands`: the one registry of item actions, its layout; the commands in
`opening-commands.ts`, `transfer-commands.ts`, `archive-commands.ts`, `organising-commands.ts`, their types in
`item-scope.ts`, greyed reasons in `item-command-texts.ts`), `library/selection-bar.component.ts`,
`library/quick-links/quick-links.component.ts`, `library/topbar/search-box.component.ts` (recent searches). Styles:
`styles/file-management/item-menu.css` (`item-menu*`), `styles/phone-sheets.css`. Check in a real browser:
`agents/tools/visual-check/context-menus.mjs`.

## How it works

- One menu for the app, rendered by `sfe-context-menu` (root component). An element with a menu declares a
  `MenuTarget` (`{kind, key, name, entries(), touch?(), item?}`): `[sfeContextMenu]="target"`, or
  `useContextMenu(() => target)` in a component's constructor for its host. The innermost element wins (the outer
  ones see `defaultPrevented`).
- A right click on nothing with a menu: the page's menu, `ContextMenu.page`, set by `usePageMenu(target)` in a page's
  constructor (cleared when it is destroyed): the listing page (`FolderMenu.target()`), the player page.
- No menu at all (the browser's prevented too) where nothing has a menu inside a `<dialog>` (sheets, the viewer's bar,
  the picture editor and its canvas) or an area marked `data-context-menu="none"` (the folder picker); Shift and text
  fields still give the browser's. An area marked `data-context-menu="own"` is left alone, links included: the
  viewer's stage when it shows a reader or editor (anything but a picture or a video), which handle right clicks
  themselves. A new viewer or editor with its own right click goes in such an area.
- Modal dialogs: while one is open the rest of the page is inert and below the top layer, so `sfe-context-menu` moves
  its host element into the dialog the trigger is in (else the last `dialog[open]` matching `:modal`), and back home
  when closed; its layer (`.context-menu-layer`) is a `popover="manual"` shown after render (top layer, above the
  dialog). jsdom has no popovers and refuses focus inside an element with a `popover` attribute: the attribute is
  only set when `showPopover` exists. The menu's keys (arrows, Esc) stop propagating: the viewer's arrows and Esc
  stay out of it.
- The browser's menu is kept (`keepsBrowserMenu`): Shift held, a text field (`isTextField`: text inputs, textarea,
  contenteditable; not check boxes), a right click on selected text; and when the target has no entries.
- Touch: a target with `touch` (listed items) does it on a long press instead of the menu (select); other targets open
  the menu, a sheet at the bottom on phones.
- iOS sends no `contextmenu`: `ContextMenu` times a finger held still (`holdStart`: touch, primary, on an element
  registered with a menu; ended by a 10 px move, a scroll, `pointercancel`, the lift) and after 650 ms dispatches a
  `contextmenu` (`pointerType: 'touch'`) there, so every menu (tag chips, crumbs, recent searches, rows) and the
  long-press selection work on iPhones. A browser's own one before it (Android, ~500 ms) cancels the hold; one after
  it (a Windows touch screen sends it on the lift) is dropped; the click of the lift is swallowed. Registered elements
  get `data-menu-target`: no iOS callout or text selection on touch-only screens (`base/page.css`). Plain links keep the
  browser's own long press. e2e: `holdLikeIos` (`menus.spec.ts`), unit tests in `context-menu.spec.ts`.
- Keyboard: the ContextMenu key and Shift+F10 (`document:keydown`) open the focused element's menu under it (else the
  page's), not in text fields; the browser's own `contextmenu` that follows the key is swallowed for 800 ms (checked
  in Edge: one event after the ContextMenu key, none after Shift+F10).
- Entries: `run`; or `href` (+ `newTab`): rendered as a real `<a target="_blank" rel="noopener">`, so Open in new tab
  is a user gesture (no popup blocker) and middle click works; or `submenu` (shown in place, Back / Left arrow).
- Opening (2026-10-29, e2e `reported.spec.ts` timings): a phone sheet isn't measured (`place` only off sheets: its
  `offsetWidth` forced a layout of the menu, ~50 ms of a phone's opening); the focus goes to the first entry only when
  a mouse or the keyboard opened it (`open().touch` from the last `pointerdown`'s type, `ContextMenu`). Esc closes an
  open menu wherever the focus is (a capture `keydown` on the document, before a dialog's own Esc).
- Closing: click elsewhere, Esc/Tab (focus back to the trigger), scroll, resize, navigation; a phone sheet's backdrop
  on its `click`, not at the press (`outside` skips it): closed at the press, the tap's click went to what was under
  it (e2e `reported.spec.ts`); item menus also when the
  listing changes (`ItemMenu`, `ListingStore.generation`, skipping the effect's first run). A change-feed refresh
  (`ListingStore.refresh`) keeps `generation`: the menu stays, unless its item left the listing (deleted or moved
  elsewhere): closed with a toast saying so (`ItemMenu`, decided 2026-10-29; `files.spec.ts`).
- **Android's Back** closes the open menu and stays on the page: a `CloseWatcher` per menu opened (Chromium 120+;
  `watch` in `ContextMenuComponent`, destroyed when the menu closes otherwise, so the next Back is the page's). Modal
  dialogs (`showModal`: sheets, the viewer) get Back from the browser itself. Safari has no close watchers (and iOS
  no Back button). e2e `menus.spec.ts` asks the newest watcher, as the system does.
- A phone sheet (`max-width: 640px`, `isSheet`) closes neither on scroll nor on any resize (the address bar, turning
  the phone: laid out by its CSS, decided 2026-10-29). Turned wider than 640 px, a finger's menu becomes a popup
  placed again under its button (`onResize`; the page's scroll in the next 500 ms is part of the resize); a mouse's
  menu closes on a resize. A popup is at most the window's height and scrolls inside itself
  (`file-management/item-menu.css`), always placed inside the window (`place`). With a mouse (`any-pointer: fine`)
  opening it freezes the page (`html:has(.sheet-backdrop)`); on touch screens the page's root is left alone (its
  `overflow: hidden` brought back Android Chrome's address bar: the viewport got shorter and the selection bar jumped;
  changed 2026-10-29), the backdrop has `touch-action: none` and the sheet `overscroll-behavior: contain` instead
  (`phone-sheets.css`; e2e `reported.spec.ts`).

## Groups, greyed entries, one registry (2.0 step 2.9, 2026-11-23)

- `MenuEntry.group`: a line (`.item-menu-divider`, `role="separator"`) between two entries of different groups;
  entries without a group (the viewer's, the player's) get none. The viewer strips the item menu's groups.
- **Item actions live in one registry**, `ItemCommands`: `entry(id, scope)` (`ItemScope`: the item clicked and the
  targets, the selection when the item is in it) and `menu(scope)`, laid out by `LAYOUT` (2026-12-23, "Draft 2"):
  **quick** (Cut, Copy, Rename, Share, Delete: a row of icon buttons at the top, `QUICK_GROUP`, `quickLabel` drops the
  "…"; Left/Right move along it) → open (Open, **More ways to open ▸** `openWith`: new tab, containing folder, open as
  text/archive, read as comic) → play → edit → place (Paste, Move to…, Copy to…, Download) → organise
  (**Organise ▸** `organise`: tags, favourite, rating, watched, collection, quick link, home folder; **Archive ▸**) →
  collection → manage (Scans and previews…, Folder access…) → properties (Copy full path, versions, Properties). A
  submenu with one entry left is shown flat. Submenus nest: `ContextMenuComponent.submenus` is a stack, Back pops.
- Menus opened from a button (`showAt`, `OpenMenu.button`) ignore presses on that button (it toggles); a menu opened
  by a right click closes on any press outside the menu, inside the element right-clicked too (the viewer's stage).
- The item menu (`ItemMenu.entries`), the selection bar (its buttons and its "⋯" entries: `actions`, `more`) and the
  folder menu (quick link, Folder access…, Copy full path of a folder, through `FolderMenu.shared`) take their entries
  from it: one label, hint and run per action. A new action on listed items is a command there, never a copy in a
  component.
- A command returns **null where it doesn't apply** (the kind of item, how many are selected, a server without the
  editor or the dialog, searching): hidden. **What the rights don't allow** is returned greyed out (`refused()`:
  `disabled`, the hint replaced by the reason, `refusedText`), shown under the label on touch screens
  (`.item-menu-reason`, `@media (hover: none)`). Hidden, not greyed: quick links (not an account's), Copy full path
  (a setting), Scans and previews… and Folder access… (an administrator's right), Properties (no browse right).
- The selection bar shows only what the selection may use (no greyed buttons: little room); Tags only with files.
- Test helpers `src/testing/menus.ts`: `usableIds`, `greyedIds`, `entryOf` (submenus opened in place).
- The picture editor is `[data-entry="editPicture"]` in the viewer's menu too (its own `crop` entry went, 2026-12-03:
  docs-screenshots, visual-check `context-menus.mjs` and `narrow-audit.mjs` click it).
- Tools clicking an extraction open `[data-entry="archive"]` first (docs-screenshots `archive`, visual-check
  `archive-viewer.mjs`, e2e `fromItemMenuEntry(…, 'archive')`).

## Which menu (built so far)

| Where | Target | Entries |
|---|---|---|
| File tile / row, folder card | `file` / `folder` (`ItemMenu.target`) | `ItemCommands.menu` (groups above); none of the Open ones for a selection of several |
| Listing background, counts, buttons of the page | `background` (`FolderMenu.target`) | Folder: Refresh, Open in new tab · New folder, New file, Upload files / a folder · Paste, Select all · Tags of this folder, Scans and previews, quick link, Folder access… · Copy full path · Properties. Search: Search again, Open in new tab · Select all · Tag the results, Search in · Copy link |
| Breadcrumbs, up / previous / next, a search result's folder | `folderLink` (`FolderMenu.linkTarget`) | Open, Open in new tab · Paste into · quick link · Copy full path · Properties |
| Quick link | `folderLink` / `fileLink` | Its folder's entries (or Show in its folder, Open in new tab, Copy full path, Properties), then Move up / down, Remove; only those when it's not found any more |
| Recent search | `historyEntry` | Search, Open in new tab, Remove from the history |
| Viewer: its ⋮ (every file), a right click on the stage (pictures, videos and audio: `stageMenu`; documents keep their own menu or the browser's) | `file` (`viewer:<path>`) | Group `view`: a video's or an audio file's player `menuEntries()` (audio: Play, Speed, Loop, Mute) (Play, Speed › rates, Loop, Mute, Save this frame, Full screen, Picture in picture), Actual size / Fit, Open in a new window, Copy link at this time, external player. Then `ItemMenu.entries(item, true)` whole, with its groups and greyed reasons (the file alone, not the listing's selection), less Open (`ViewerMenu`: `HIDDEN`); keys shown only where the viewer handles them (`VIEWER_KEYS`: E, T, and the listing's Del, F2, Ctrl+X, Ctrl+C, Alt+Enter run by `ViewerItemKeys`), Open containing folder closes the viewer first, Open in new tab keeps the viewer's address (`&asArchive=1`). The viewer follows a rename or a removal ([viewer-follow](viewer-follow.md)) |
| Tag chips that search: on items (`sfe-item-tags`), in the sidebar, in the viewer's bar | `tag` (`TagMenu.target(tag, file?)`) | Search this tag, Search in new tab, Add to the search (searching, not there yet), Leave out of the search / Search without this tag (`-t:"…"`), Remove from this file (`tags.assign` on the file), Edit the tag… (`tags.manage`) |
| Files of Duplicates, Similar videos, Missing files' candidates (`li[sfeTrackingFile]`, `tracking-parts.ts`) | `file` (`tracking:<path>`) | Open in new tab, Open containing folder (the panel's `openFolder`), the folder in a new tab, Download, Copy full path; the row's buttons (Delete, Choose…) stay buttons. Missing files themselves: none (they aren't there) |
| Trash entries (`files/deleting/trash-section.component.ts`) | `trash` (`trash:<id>`) | Restore, Delete for good… (rights and not busy, as the buttons), Open its folder, the folder in a new tab |
| Move / copy jobs (operations panel), uploads (its panel, Administration › Uploads) | `job` | Their buttons as entries (Cancel / Close; Pause / Resume, Cancel / Close; Cancel), then `FolderMenu.targetEntries(target)`: Open the folder, the folder in a new tab |
| A link with no menu of its own (main menu, administration, empty states, brand) | `appLink` (`ContextMenu.linkTarget`) | Open (a click on it), Open in new tab, Copy link address |
| Administration page, elsewhere (`admin-page.component.ts`) | `page` (`ContextMenu.pageTarget`) | Back, Reload, Open in new tab, Copy page link |
| Player page (`player?path=`) | `page` | The player's entries, Copy link at this time, external player, Download, Copy full path |

- Links: a file's `ItemActions.fileUrl` (its `view?path=` page for formats with one, else the raw file); a listing's
  `ListingStore.pageUrl(params)` (what RouterLink makes: `LocationStrategy.prepareExternalUrl`, so it holds under a
  virtual directory).
- A link with no menu of its own (an `a[href]` leading elsewhere: not `#…`, not a download) reached by the page
  fallback gets a link menu (`ContextMenu.linkTarget`: Open, as a click on it; Open in new tab; Copy link address),
  also from the keyboard, also inside a dialog.
- File readers and editors (text, Markdown, JSON, CSV, PDF, EPUB) are left as they are: their own right
  click, else the browser's (decided 2026-10-23; the viewer's stage is `data-context-menu="own"` for them).
- A folder link knows only its path: no entry needing the folder's own rules (Paste into is checked by the server).

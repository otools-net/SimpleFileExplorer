# Plan: audio player, the item menu in the viewer, a fuller picture editor, an order per folder

Asked by the owner on 2026-12-03. Five parts (A to E), cut into **steps of one session each**. Code they touch:
`src/Sfe.Web/src/app/player/`, `app/library/viewer/`, `app/files/commands/`, `app/editor/`, `styles/video-player/`,
`styles/viewer.css`, `styles/editor.css`, `app/library/` (`library-route.ts`, `location/`). Nothing changes on the
server unless a step says so (A.4, C.8, E.1). Delete this plan once all parts are done, moving what stays true into the feature notes ([AGENTS.md](../../../AGENTS.md)).

## How to work this plan

- A session takes the first unticked step of a feature; the parts are independent, except B.2 after A.2
  (audio gets the same menu). Tick the step **in the commit that does it**, with a few words worth knowing.
- Each step follows the usual rules: tests, changelog line under `## Unreleased`, user docs with screenshots, texts
  with the `user-texts` skill, [readability](readability.md) limits, e2e on phones for what phones see
  ([testing-e2e](testing-e2e.md)), feature note updated.
- A decision taken on the way goes under "Decisions" with its date.
- **D1:** nothing here is merged into `main` before 2.0.0 is released.

## Decisions

Taken by the owner on 2026-12-03:

- **D1** These features go into the release after 2.0.0 (now at rc.1, which only takes fixes).
- **D2** At the end of an audio file the next audio file of the listing plays, with a "Play next" toggle remembered
  per browser; Loop wins over it.
- **D3** The cover picture stored inside audio files comes later, as step A.4.
- **D4** The file shown in the viewer deleted or moved away: the next file is shown, else the previous one, else the
  viewer closes.
- **D5** Drawn shapes stay movable until the picture is saved or cropped / rotated (step C.6); before that step, a
  shape is only undone.
- **D6** A library for the drawing layer (Konva) or our own canvas code: decided by the measurements of C.0, leaning
  to our own code until C.6. **Decided 2026-12-03 (C.0): our own code** on the existing operations (`EDIT_KINDS`),
  with `perfect-freehand` (MIT, 1.2.3, no dependencies, a few kB) for the pen's strokes only. Why not Konva (MIT,
  10.12, ~150 kB minified): the editor is in the listing dialogs chunk, fetched after the first render of every
  listing (bundle-size.md), and Konva would replace the edit model (a list of operations rendered from the
  original) by its own scene graph. Lines, arrows, boxes, ellipses and text are a few canvas calls each; hit tests for
  C.6 are distances to segments and boxes.
- **D7** The menu entry "Crop…" becomes "Edit picture…"; the key E stays.
- **D8** A button that opens the dialog picking where to copy or move is named "Copy to…" / "Move to…" (step D.1).
- **D9** In the picture editor "Save a copy" is the default save, and asks where: the editor's folder or the
  picture's own folder (step C.8).

Open, asked on 2026-12-03 with step E (the plan follows the recommendation until told otherwise):

| # | Question | Recommendation |
|---|---|---|
| D10 | Where is a folder's own order kept: with the account on the server, or in the browser? | The account: it follows to the phone and through renames, as quick links and the home folder do |
| D11 | Does a subfolder take the order of the folder above it? | No: each folder has its own or none, as in Windows Explorer; "this folder and its subfolders" can come later |
| D12 | Is the view (grid, list, single) remembered per folder too? | Not now: it stays one choice per browser; the table of E.1 leaves room for it |

## A. Audio player

Today: a bare `<audio controls>` in the viewer (`viewer.component.html`), in the archive viewer
(`archive-view.component.html`) and nowhere else; no keys, no speed, no loop, the browser's own look; a right click
gives the browser's menu.

Design: a new `sfe-audio-player` in `app/player/`, **not** a mode of `VideoPlayerComponent` (399 lines, and half of it
is about a picture: fullscreen, cinema, frame capture, trickplay, controls that hide). It reuses what is already apart:
`SeekBar`, `seek-streak`, `player-keys`, `player-menus` (seek, speed, loop entries), `player-texts`, the overflow row
and the control row's styles. Its controls always show. Layout, top to bottom: the cover area (the `audio` icon, the
file's name; the cover with A.4), the seek bar with both times, one row: Back, Play, Forward, Speed, Loop, Play next,
Mute and volume.

- [x] **A.1 Shared parts take any media element.** Refactoring only, own commit: the helpers of `app/player/` that
  type `HTMLVideoElement` but only use `HTMLMediaElement` members are widened (`SeekBar`, `player-keys`,
  `PlayerSource` where it applies); the control row's CSS that both players need moves out of the video-only rules.
  No behaviour change; the video specs pass untouched.
  Done 2026-12-03: `SeekBar` takes `media()`, a `SeekSource` and a `SeekBarPreview`; F, S, C are optional in
  `PlayerKeyActions`; `seekEntry`, `speedEntry`, `loopEntry` take a `PlayerTexts`. No CSS moved: the control row's
  classes (`.player-row`, `.player-button`, `.player-seek`…) are not scoped to the video player.
- [x] **A.2 `sfe-audio-player` in the viewer.** The component (inputs `src`, `name`, `seekStep`, `loop`; output
  `unsupported`, `ended`), the same keys as the video (Space, ← →, M, L, speed keys: `runPlayerKey`), the same
  settings (`seekSeconds`, `loop`), speed handled as the video's, `menuEntries()` (Play, Speed ▸, Loop, Mute).
  The viewer uses it for `audio`; the unsupported message stays. The archive viewer uses it too. Phone layout: the
  row is an overflow row. Tests: component spec (media element stubbed, [testing-client](testing-client.md)), viewer
  spec, e2e `audio.spec.ts` (android + iphone: play, seek, speed in the "⋯") with a committed sample long enough to
  seek (`tests/samples/media`, an mp3 of ~20 s through `update-samples.mjs`; `sine-440hz-2s.wav` is too short).
  Docs: `docs/user-guide/video-player.md` gets an "Audio" section with a screenshot, `viewer.md` its keys. Note:
  `agents/docs/features/audio-player.md` + its index line.
  Done 2026-12-03 ([audio-player](../features/audio-player.md)): no new sample (the docs library's `Music/` has a
  95 s MP3); the old e2e of the browser's audio bar (`video.spec.ts`) moved into `audio.spec.ts`; speed is the app's
  menu, not a popup; the output is `finished` (lint: no DOM event names).
- [x] **A.3 Play next, and the phone's own controls.** D2: at `ended`, the viewer steps to the next **audio** file of
  the listing (`ViewerSteps.target`, loading further pages as → does) when "Play next" is on. Media Session API
  (`navigator.mediaSession`: title = the name, play / pause / previous / next / seek handlers): the lock screen, a
  headset's buttons and the keyboard's media keys drive the player; nothing leaves the browser
  ([fully-local](fully-local.md)). Guarded where the API is missing. Tests: unit (a faked `mediaSession`), e2e for
  Play next.
  Done 2026-12-03: `ViewerSteps.target(step, accept)`, `MediaSessionLink`; Play next only in the viewer (not in
  archives). The lock screen itself is left to a check by hand on a phone.
- [ ] **A.4 Cover picture (D3, optional, server).** A thumbnail for audio = the picture attached to the file, read
  by ffmpeg (`-an -map 0:v`), through the existing thumbnail cache and its right; none → the icon. Tiles and the
  player show it; Media Session `artwork` gets it. Needs: [thumbnails](../features/thumbnails.md) read first, both
  providers untouched (no schema) or a migration if "has no cover" is remembered, a sample mp3 with a cover, Linux
  run of the new .NET tests, the connection previews path decided (likely not at first).
  Server part done 2026-12-07 by epic step B7.7 ([audio-thumbnails](../features/audio-thumbnails.md)): tiles show
  the cover, else a waveform. Left: the cover in the players and Media Session `artwork`.

Not in this plan: playing on while the viewer is closed (a mini player in the page), playlists, the server converting
audio formats the browser can't play (video streams only do videos; the external player link stays the way out).

## B. The item menu on the file shown in the viewer

Today a right click on a picture or a video (and the bar's ⋮) already opens a menu, `ViewerMenu.entries`: the
viewer's own entries, then only Copy, Copy to… and Properties of the item menu. Rename, Delete, Move, Cut, Tags,
Compress, Previous versions… are left out on purpose: "the viewer doesn't follow a file that changes or goes"
([context-menu](../features/context-menu.md)). So the work is to make it follow, then show everything.

- [x] **B.1 The viewer follows the file shown.** Renamed (here or elsewhere, the change feed): the viewer shows it
  under its new name, same position, a playing video not restarted (the `@for` tracks the path: track an identity that
  survives a rename, or keep the element). Deleted or moved out of the listing: D4, with the toast the item menu
  already has for "no longer in this folder" when it wasn't this tab's doing. Today `ViewerComponent.item` falls back
  to the stale opened item (`viewer.component.ts:140`): replace that by this rule. Check first: how `ListingStore`
  applies a rename (old path → new path must be knowable), and that the name, delete, move, tags and properties
  dialogs open **above** the viewer's modal `<dialog>` and give the focus back to it. Tests: viewer spec (rename,
  delete of first / middle / last / only file, a change-feed removal), e2e in `viewers.spec.ts`.
  Done 2026-12-03 ([viewer-follow](../features/viewer-follow.md)): a rename made elsewhere reaches the tab as a
  refresh, so it is treated as the file leaving (toast, next file). The e2e check comes with B.2, which gives the
  viewer its Rename and Delete.
- [x] **B.2 One menu: the item's, plus the viewer's.** `ViewerMenu.entries` = a first group "view" (a video's or an
  audio file's player entries, Actual size / Fit, Open in a new window, Copy link at this time, external player) then
  `ItemCommands.menu({ item, targets: [item] })` whole, **with its groups and greyed reasons**, for the file alone
  (never the listing's selection). Dropped from the viewer's own list because the registry has them: Crop / Edit,
  quick link, Copy full path, Open in new tab, Download (one label and hint per action: the registry's rule). Hidden
  there: Open (it is open). Shortcuts shown only for keys the viewer handles. `stageTarget` also covers `audio`
  (after A.2); documents keep their own right click (decided 2026-10-23, unchanged). The ⋮ of the bar shows the same
  menu, for every file. Tests: `viewer-menu` spec comparing its ids with the item menu's for a picture, a video, a
  read-only folder, an account without rights; `menus.spec.ts` e2e (right click, and the hold on an iPhone);
  `agents/tools/visual-check/context-menus.mjs` run.
  Done 2026-12-03 for pictures and videos (`viewer-menu.spec.ts`, e2e `viewer-menu.spec.ts`); audio joins with A.2.
  Without the right, Crop… is now greyed with its reason in the viewer (the registry's rule), no longer hidden.
  Screenshot `viewer-menu.png` retaken with B.3.
- [x] **B.3 The listing's keys in the viewer.** Delete / Shift+Delete, F2, Ctrl+C, Alt+Enter act on the file shown
  (`viewer-keys.ts`), not in text fields or readers that own those keys (the stage marked `own`). Docs: `viewer.md`
  (menu table, keys), `managing-files.md` one sentence; context-menu note's table row rewritten.
  Done 2026-12-03: `ViewerItemKeys` (Del, Shift+Del, F2, Ctrl+X, Ctrl+C, Alt+Enter), after the player's and the
  viewer's own keys; `viewer-menu.png` retaken. `managing-files.md` already pointed to the viewer.

## C. Picture editor: rotate, draw, write; a layout people know

Today: one tool (Crop), its button in the title bar, a right panel (ratios, numbers, list of edits), Save top right.
The model is ready for more: an edit is an `EditOperation` with a handler in `EDIT_KINDS` and a tool in
`EDITOR_TOOLS`; the browser renders, the server stores bytes ([picture-editor](../features/picture-editor.md)).
**The server does not change**, except for C.8.

### Layout (C.2)

Taken from what Paint.NET, GIMP, Photopea and Photoshop share on a desktop, and Google Photos / iOS Markup on a phone:

```
Desktop                                                  Phone
┌────────────────────────────────────────────────────┐  ┌──────────────────────┐
│ name.jpg  2400×1600 → 2400×1350   ↶ ↷  Copy Save ✕ │  │ ✕   ↶ ↷        Save ▾│
├───┬────────────────────────────────────────────────┤  ├──────────────────────┤
│ ⬚ │ options of the tool: colour · width · fill ·   │  │                      │
│ ✂ │ font size   (crop: ratio ▾, L T W H, Apply)    │  │       picture        │
│ ⟳ ├────────────────────────────────────────────────┤  │                      │
│ ✎ │                                                │  ├──────────────────────┤
│ ╱ │                                                │  │ options of the tool  │
│ ➚ │                   picture                      │  ├──────────────────────┤
│ ▭ │                                                │  │ ⬚ ✂ ⟳ ✎ ╱ ➚ ▭ ◯ T →  │
│ ◯ │                                                │  └──────────────────────┘
│ T │                                                │
├───┴────────────────────────────────────────────────┤
│ − 100% +  Fit        1350 × 900 px      saved to … │
└────────────────────────────────────────────────────┘
```

- **Title bar**: the name and sizes, Undo / Redo, the saves, Close. What ends the work is top right, where it is now.
- **Tool strip**, left, one column of icon buttons with hints and keys: Select (V), Crop (C), Rotate and flip (R:
  its options are four buttons), Pen (P), Line (L), Arrow (A), Rectangle (B), Ellipse (O), Text (T). On a phone: a
  row at the bottom that scrolls sideways, within the thumb's reach.
- **Options bar**, under the title bar: only what the active tool needs. Drawing tools: colour (a row of swatches +
  the browser's colour input), line width, filled or not; Text: size, colour, background. Crop: the ratio as a picker
  (the shape buttons move into its list), the Portrait / Landscape button, the four numbers, Whole picture, Apply.
- **Status bar**, bottom: zoom (−, %, +, Fit), the size in pixels, where a copy is saved. The right panel goes: its
  list of edits becomes the hint of Undo / Redo ("Undo: Crop to 800 × 600").

### Steps

- [x] **C.0 Library or own code (D6), half a session.** Measure, in the lazy editor chunk
  ([bundle-size](bundle-size.md)): Konva (MIT; shapes, handles, hit tests, touch) and `perfect-freehand` (MIT, pen
  strokes only), against own code on the operations. A candidate must be MIT-like, work fully local, export at the
  picture's full size (not the screen's), and be testable with `fakeCanvases()`. Write the choice under Decisions.
  The steps below are written for own code; with a library C.4–C.6 keep their content, not their code.
  Done 2026-12-03: own code, plus `perfect-freehand` for the pen (see Decisions).
- [x] **C.1 Room to grow.** Refactoring only, own commit: `image-editor.dialog.ts` is at 398 lines. The crop tool
  becomes its own component (frame, ratios, numbers), the dialog keeps the picture, the operations and the saves;
  `EditorTool` gets what a tool declares (its options component, whether it draws on the picture). Specs unchanged.
  Done 2026-12-03: `CropTool` (crop-tool.ts: frame, ratio, drags, numbers, `operation()`), `CropFrameComponent`,
  `CropPanelComponent` (both `display: contents`, same DOM as before); the dialog 398 → 312 lines.
- [x] **C.2 The new layout**, with Crop alone in it, plus **Redo** (Ctrl+Y, Ctrl+Shift+Z: undone operations kept until
  a new edit) and **zoom** (fit by default; wheel with Ctrl, pinch, +/−, 0 = fit; the picture pans when larger than
  the stage; pointer positions go through one screen → picture-pixel function that crop and every drawing tool use).
  D7 here (labels, hints, docs). Phone layout with it; the e2e crop specs adapted; all screenshots of
  `docs/user-guide/picture-editor.md` taken again.
  Done 2026-12-03: `EditHistory`, `EditorZoom`, `styles/editor/` (layout, crop, options); the crop hint paragraph
  left the UI (the docs keep it). Panning a zoomed picture by touch is the stage's scroll only where the picture
  doesn't take the touch (`touch-action: none` on it, for the frame's drags): revisit with C.4's tools.
- [x] **C.3 Rotate and flip.** Operations `rotate` (90° left / right, 180°) and `flip` (horizontal / vertical):
  `size` swaps the sides for 90°, `draw` uses a transform; applied at once (no Apply), each undoable. Tests: sizes,
  the pixel that moves (a 2×1 fake picture), the dialog, e2e saving a rotated copy and reading its size back.
  Known and said in the docs: a JPEG is encoded again (not a lossless rotation), as every edit here.
  Done 2026-12-03: `turn-edits.ts`, tool `rotate` (R) with `sfe-turn-panel`; tools now have ids of their own
  (`ToolId`) and the kinds they make.
- [x] **C.4 Shapes: line, arrow, rectangle, ellipse, pen.** One operation `shape` (`shape`, points in picture pixels,
  `colour`, `width`, `fill`), drawn by drag (Shift: straight lines at 45°, squares, circles), shown live on an overlay
  canvas over the result so a drag doesn't render the whole chain, added to the operations on release. Arrow head
  sized from the width. The pen smooths its points. The last colour and width are remembered per browser
  (`preferences`). New icons drawn into the local sprite. Tests: each shape's calls on a fake context, the drag in
  the dialog spec, e2e drawing an arrow with a finger and checking a pixel of the saved copy.
  Done 2026-12-03: `shape-edits.ts`, `DrawTool`, `DrawLayerComponent`, `DrawOptionsComponent`; widths are shares of
  the picture's size (four), not pixels; the e2e reads a pixel of the result canvas, not of the saved copy.
- [x] **C.5 Text.** A click places a text box (a `<textarea>` over the picture, in the picture's scale); Enter adds a
  line, Ctrl+Enter or a click outside places it, Esc drops it. Operation `text` (position, lines, size, colour,
  optional background) drawn with `fillText` in the system's sans-serif (no font downloaded). The editor's keys (C, R,
  P…) and the dialog's Esc stay out of the text box; the browser's own right click stays in it. Tests as C.4.
  Done 2026-12-03: `text-edits.ts`, `TextLayerComponent`; the editor's keys moved to `editor-keys.ts` first
  (refactoring commit). The e2e build's first try can fail on a stale static web asset; the tool's second try builds.
- [x] **C.6 Select, move, change, delete (D5).** The Select tool picks a shape or a text placed since the last crop /
  rotate (those fix what is under them): move it, drag its handles, change its colour or width in the options bar,
  edit a text by double click, Delete removes it; each change replaces its operation and is one Undo. Hit tests in
  picture pixels with a tolerance that grows on touch screens.
  Done 2026-12-03: `selection.ts`, `EditorSelection`, `SelectLayerComponent`; the history became snapshots;
  the pinch moved into `EditorZoom` first (refactoring commit).
- [x] **C.7 Finish.** User docs rewritten whole (`picture-editor.md`: the layout, each tool, the keys table, new
  screenshots through the docs-screenshots scenes), the feature note brought up to date, a11y pass (`a11y.spec.ts`:
  the tool strip is a `toolbar` with `aria-pressed`, every option labelled, everything reachable by keys), the
  canvas-refused path still checked first (manual Firefox check of the note), then this plan deleted
  (once A, B, D and E are done too).

  Done 2026-12-03: docs written step by step (C.2–C.8), every editor screenshot retaken; `a11y.spec.ts` audits the
  editor with each tool and the audio player (no serious or critical finding). **Left for the owner**: the manual
  Firefox check of the picture-editor note (`privacy.resistFingerprinting`), which no automated browser can do.
- [x] **C.8 "Save a copy" first, asking where (D9).** May be taken any time after C.1. "Save a copy" becomes the
  primary button and Ctrl+S; "Save" (over the original) the second one, Ctrl+Shift+S, still only for those who may
  replace the file. Save a copy opens a small choice: **the editor's folder** (`Editor:OutputFolder`, its path shown)
  or **the same folder as the picture** (saved as `name (edited).ext`), the last choice remembered per browser and
  preselected, Enter confirms. Without an output folder set, or when the picture is already inside it, there is one
  place: no question. An option greyed out with its reason when the account may not add files there.
  **Server** (the only server change of C): `POST api/editor/images` takes where the copy goes (a query value, the
  default = today's behaviour, so older clients and `Sfe.Client` keep working); `EditedImages.TargetFolder` and the
  route's right check (`Rights.EditImages` at the folder written to) follow it; `GET api/editor/images/access` also
  tells which places this account may write, so the dialog greys out before the upload. OpenAPI baseline and
  `Sfe.Client` updated ([api-versioning](api-versioning.md)), no database change. Tests: `EditorTests` (both places,
  refused folder, default unchanged; Linux run), dialog spec, e2e on phones. Docs: `picture-editor.md` (saving, the
  keys table changes), the `editor.outputFolder` setting's hint.

  Done 2026-12-03: `EditedImagePlace`, `copyPlaces`, `copy-places.ts`; the saves moved to `EditorSaving` first
  (refactoring commit); the OpenAPI baseline and the generated client follow.

Kept out: resize, brightness / contrast / filters, eraser and fill bucket (they need pixel work, not shapes), layers,
blur / pixelate to hide parts (worth its own step later: it is what people annotate screenshots for).

## D. Small things

- [x] **D.1 "Copy to…" and "Move to…" on every button that opens the folder dialog (D8).** The selection bar's
  buttons say "Move" and "Copy" (`selection-bar.component.html`) while the menu entries they run say "Move to…" and
  "Copy to…" (`transfer-commands.ts`): the buttons show the entry's own label (`entry.label`, one label per action).
  "Copy" alone stays for what copies at once (the clipboard's Ctrl+C, Copy in Properties and tokens). Look for others:
  the operations panel, quick-link drops, the archive viewer, connections. Check the selection bar's overflow row
  still fits on phones with the longer labels (e2e `selection.spec.ts`, quick set); docs and screenshots naming the
  buttons (`managing-files.md`) follow.
  Done 2026-12-03: only the selection bar's two buttons had the short names (the transfer dialog's Move / Copy
  confirm the action and stay); no screenshot shows them.

## E. An order per folder

Today the order is in the address (`?sort=&desc=1`, `library-route.ts`) and every folder link carries it
(`ListingStore.linkParams`): one order for all folders while browsing, name by default. Asked: a folder listed by
name, one of its subfolders by date.

Design: the order that travels stays as it is (the order "for all folders"). A folder can also have **its own
order**, which wins there and only there: going into it lists it its way, leaving it gives the travelling order
back. In the location bar, next to the sort: a toggle "Keep this order for this folder" (a pin, `aria-pressed`, the
hint saying which case applies); the same entry in the folder's menu (`FolderMenu`, group `view`). While it is on,
changing the sort there changes the folder's own order; turning it off forgets it. Folders only: a search keeps its
own orders (`SEARCH_SORTS`).

- [x] **E.1 Server: the orders kept (D10).** Table `FolderOrders` `(UserId, TenantId, ConnectionId?, Path)` → sort,
  descending; migrations for the three providers ([database](database.md), tested path:
  [production-upgrades](production-upgrades.md)); a service after `HomeFolderService`'s pattern; `PathMoves` moves
  and deletes rows with their folder ([path-moves](../features/path-moves.md)), connection folders by their
  connection; rows go with the account and the space. Routes under `api/me/` (`PUT` / `DELETE` for one folder), a
  right as `account.homeFolder` (members, not guests: a guest's choice stays in the address), in `Sfe.Client` and the
  OpenAPI baseline. **No extra request per listing** ([scale](scale.md)): the browse answer carries the folder's own
  order when there is one (one indexed lookup), and applies it when the request names no sort and says so. Unknown
  or search-only sorts stored by an older version fall back to name. Tests: service, routes and rights, a rename and
  a delete of the folder and of a parent, both kinds of listing (library, connection), SQL Server + PostgreSQL
  migration tests, Linux run.
- [x] **E.2 Client: the pin and the rule.** Decide first, and write it in the note: which wins when the address
  names a sort and the folder has its own (proposal: the folder's own, links between folders marking the travelling
  order apart so a shared link's explicit `sort=` still wins when opened fresh). `ListingStore` and
  `library-route.ts` (`currentSort` takes the folder's order), the snapshot key and position restore unchanged for
  Back (`listing-position.ts`: the order when the page was left must be the order restored), the viewer's stepping
  and Play next (A.3) following the order shown. The location bar's toggle and the menu entry, phone layout
  (overflow row). Tests: store and route specs, location spec, e2e `location.spec.ts` on phones (folder by name,
  subfolder pinned by date, in and out, Back). Docs: `browsing.md` with a screenshot; feature note
  `agents/docs/features/folder-order.md` + its index line; changelog.

Done 2026-12-03 (E.1 and E.2 together, [folder-order](../features/folder-order.md)): library folders only (no
`ConnectionId`: connection folders keep none for now); the rule chosen: a folder's own order wins over the address,
an address with `sort=` included. The PostgreSQL migration, `FolderOrderTests` and `EditorTests`
passed on PostgreSQL 18 (`agents/tools/postgres-check`, 2026-12-04); the SQL Server migration ran on LocalDB
(`SqlServerMigrationTests`).

## Progress

Each step's box above is ticked in its commit.

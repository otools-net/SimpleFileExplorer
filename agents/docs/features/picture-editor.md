# Picture editor

Code: client `src/app/editor/` (`ImageEditorDialog`, `edits.ts`, `crop.ts`, the crop tool in `crop-tool.ts`,
`crop-frame.component.ts`, `crop-panel.component.ts`); server
`src/Sfe.Core/Editing/EditedImages.cs`, `Sfe.Api/Endpoints/Viewers/EditorEndpoints.cs` (`POST` / `PUT
api/editor/images`, `GET api/editor/images/access`). Tests: `EditorTests`, `image-editor.dialog.spec.ts`.

- **Layout** (2026-12-03, plan C.2; Paint.NET / Photopea on a desktop, Google Photos / iOS Markup on a phone): grid
  areas bar / options / tools + stage / status (`styles/editor/layout.css`); ≤ 640 px: bar / stage / options / tools,
  no status bar. The options bar shows the active tool's options (`sfe-crop-panel` for crop: a ratio picker opening
  `.aspect-menu` with the `.aspect-choice` radios, always in the DOM, `hidden` when shut; it opens upwards on phones).
- **Phone turned sideways** (`min-width: 641px`, `max-height: 500px`, `pointer: coarse`; e2e `landscape`): the tools in
  two columns, no status bar. The tool buttons are `flex: none`: the column squeezed them to 38×22 (under the 24 px
  tap target); it scrolls instead when they don't fit.
- **Undo / Redo**: `EditHistory` (`edit-history.ts`) keeps snapshots of the list of edits, each with its name: `add`
  an edit, or `replace(index, edit | null, label)` one (moved, changed, deleted); a new change clears what Redo would
  bring back; the hints name the change (`undoHint`, `redoHint`). Ctrl+Z, Ctrl+Y, Ctrl+Shift+Z.
- **Zoom**: `EditorZoom` (`editor-zoom.ts`): `level` null = fit (CSS `max-width/height: calc(100cq… - 32px)` on the
  canvas, the stage a size container), else the picture's box in px (`.editor-stage.zoomed`, the stage scrolls). The
  fit level is measured from the stage (skipped while it has no size: jsdom, hidden); every render fits again. −, +, 0,
  Ctrl+wheel, `PinchGesture` (as the viewer). Tools measure the picture's box (`getBoundingClientRect`), so they work
  at any zoom.
- **Tools and kinds**: `EDITOR_TOOLS` lists tools (`ToolId`) with the `kinds` of edit they make; `EDIT_KINDS` the
  handlers, each kind in a file of its own (`turn-edits.ts`: `rotate` in quarter turns clockwise, `flip`
  horizontal / vertical; drawn by moving the origin then `rotate` / `scale`). A tool whose buttons edit at once emits
  the operation (`sfe-turn-panel` → `addEdit`). Tests: `fakeCanvases().calls` records every context call.
- **Drawing** (plan C.4): kind `shape` (`shape-edits.ts`: line, arrow, rect, ellipse from the first to the last
  point; pen through all, outlined by `perfect-freehand` and filled), one tool per shape (`isShapeTool`).
  `DrawTool` keeps colour, width (a share of the picture's longer side, at least 2 px: `SIZES`) and fill, in
  `sfe.editor.colour` / `size` / `fill`. `DrawLayerComponent` takes the drags over the picture and previews on a
  canvas of its box's size × `devicePixelRatio` (not the picture's: a 6000 px photo would be 100 MB), scaled to
  picture pixels; the edit is emitted on the lift (`drawn` → `addEdit`), a click without a drag draws nothing but a
  pen dot. Shift: `constrain`.
- **Text** (plan C.5): kind `text` (`text-edits.ts`: lines from a top-left point, `textBaseline` top, line height
  1.25, the system's sans-serif at 600, no font downloaded; `background` = a box of the opposite tone, `isLight`).
  `TextLayerComponent`: a press on `.text-layer` places the text being typed (`commit`) and opens a `<textarea>`
  there, scaled to the screen (`font` from the picture's letters × the layer's scale), focused by an
  `afterRenderEffect`; Ctrl+Enter or a blur places it, Esc drops it (`preventDefault`: the dialog's cancel doesn't
  fire), every key stops at the box except Ctrl+S (placed, then saved). `edited()` commits it before a save. Text
  size and background are `DrawTool`'s (`sfe.editor.textSize`, `textBackground`).
- **Select** (plan C.6, decision D5): `selection.ts` (pure: `firstMovable` = after the last crop / rotate / flip,
  `hitTest` topmost first with a reach of 6 screen px, 16 for a finger, `boundsOf`, `moved`, `handlesOf`: a line's
  ends or a box's two corners, none for pen or text), `EditorSelection` (state and the history steps: dropped,
  `restyle` from the options bar's `changed`, `delete`, text changed through the text tool: `editText` → the text
  layer's `edit`, then `textWritten` / `cleared` / `dropped`), `SelectLayerComponent` (a press selects; a drag past
  3 px emits `grabbed` so the dialog renders without the edit (`render(hidden)`), previews it on its canvas, emits
  `dropped` on the lift). Handles work only on the edit already selected. Selecting adopts its colour and width
  (`DrawTool.adopt`). `render` resets the crop frame and the zoom only when the picture's size changed.
- **Where a copy goes** (plan C.8, decision D9): `POST api/editor/images?place=output|beside` (`EditedImagePlace`;
  left out = output, as before: older clients and `Sfe.Client` unchanged; another word: 400). `GET …/access` adds
  `copyPlaces` (`EditedImageCopyPlaces`: `outputFolder`, null when it is the picture's own folder, and whether the
  account may write in each: `files.edit` there, a folder SFE writes to). The client (`copy-places.ts`): Save a copy is
  the primary button; with two places it opens the app's menu (`ContextMenu.toggle`, kind `overflow`) with both, the
  last chosen first (`sfe.editor.copyPlace`), greyed with a reason; Ctrl+S saves where the last copy went
  (`quickCopyPlace`), Ctrl+Shift+S over the original. Saves live in `EditorSaving` (`editor-saving.ts`).
- **Menu entry**: "Edit picture…" (`editPicture`, icon `edit`; was "Crop…", decision D7).
- **What is sent is spooled to a file** of the work folder (`EditedImages.SpoolFolder`, `editor/`, `DeleteOnClose`),
  checked and copied from there, never held in memory whole (first audit #9, plan 6.2); saving over goes through
  `FileContent.OverwriteAsync(…, Stream, …)`, whose version token is read back from the file written.
- The browser edits, the server stores.
- `editor/edits.ts`: an edit is an `EditOperation` (kind + parameters) with an `EDIT_KINDS` handler (`size`, `draw` on
  a 2D canvas, `describe`) and a tool in `EDITOR_TOOLS`; `renderEdits` applies the list in turn from the original (each
  step a new canvas), `encode` = `canvas.toBlob` in the original's type if JPEG/PNG/WebP, else PNG, at
  `config.editor.quality`.
- A new edit (rotate, flip, resize) = a new operation + handler + tool (+ its panel in `ImageEditorDialog`); nothing
  changes on the server.
- The dialog loads the original through `urls.original` (always `api/files/raw`: a data server's picture would taint
  the canvas) via `PICTURE_LOADER` (tests provide fake pictures; `fakeCanvases()` stubs `getContext`/`toBlob`).
- Crop coordinates are in pixels of the current result (`crop.ts`, whole pixels; `ASPECTS` lists each ratio with its
  portrait twin, which `flipAspect` relies on; picking one = `largestAround` the frame's centre); drags scale screen →
  picture pixels by the `.crop-layer` box (`.crop-clip` around it reaches past the picture so edge handles aren't cut).
- Save: `POST api/editor/images?path=` with the raw bytes (no JSON, any Content-Type) → `EditedImages.SaveAsync`:
  buffers ≤ 200 MB (`RequestSizeLimitAttribute` lifts Kestrel's 30 MB), sniffs JPEG/PNG/WebP and needs a readable size
  (`MediaDimensions.ReadImageHeader`), writes `FileMode.CreateNew` to `Editor:OutputFolder` + the original's folder
  (`name (2).ext`...; empty setting or already inside it → beside the original, `name (edited)`), then
  `DirectoryIndexer.IndexFilesAsync`.
- Errors are 404/400/413/500, never 409 (the client's `Api` resolves 409s).
- **Save over** (1.75.0): `PUT api/editor/images?path=&session=`, raw bytes, `If-Match` →
  `EditedImages.SaveOverAsync` → `FileContent.OverwriteAsync` (as text: version check 412/428, previous version in
  the trash once per `session`, index row refreshed with the new width/height, 409 link/read-only/scan). The rule is
  `TextEndpoints.AccessTo(...).Overwrite` (Replace's) + `files.edit` at the folder + a JPEG/PNG/WebP file
  (`SavesInPlace`); the bytes must be the file's own format (`OtherFormat` → 400). The answer: `SavedImage` (size,
  version, modified, trashId).
- The dialog asks `GET api/editor/images/access` (version + `overwrite`) when it opens; without an answer only
  Save a copy shows. Ctrl+S = Save when allowed, Ctrl+Shift+S = copy; a 412 asks (`confirm`) and saves with `*`.
- This tab gets no change-feed event for its own save (`X-SFE-Tab`): the dialog calls `ListingStore.applySaved`,
  which also `markSaved`s the path; `withVersion` (`config.service.ts`) then adds `?v=<time>` to that file's
  `api/` addresses only (tiles, viewer), so the `<img>`s fetch it again. Other addresses stay unversioned (specs
  and the animated hover compare them).
- `editor.outputFolder` is per library (`PerLibraryKeys`); `/api/config` `editor` is null without `files.edit`.
- **Canvas read-back asked first** (`core/browser/canvas-probe.ts`, 2.0 step 1.2): the editor's Save (`encode` =
  `toBlob`) and the player's "Save this frame" (`player/frame-capture.ts`) read a canvas back. Firefox with
  `privacy.resistFingerprinting` gives a blank (or random) picture instead, and shows its permission prompt only for a
  read made inside a click or key press. So `canvasCheck()` runs synchronously at the start of `open()` and
  `saveFrame()` (before any `await`): draws a known colour on a 32×32 canvas (not a tiny one: those may be let
  through), reads it with `getImageData` (synchronous, same prompt as `toBlob`), ±16 per channel allowed (Firefox's
  milder protection nudges values). Refused (or no 2D context, or a throw) → an error toast `CANVAS_REFUSED` (15 s),
  the editor isn't opened, no frame saved. Tests: `fakeCanvases({ readable: false })` (white read-back).
- **Manual Firefox check** (no automated browser has the prompt): `about:config` →
  `privacy.resistFingerprinting` = true; open a picture → Crop… → the toast shows and the prompt icon appears in the
  address bar; allow it ("Allow" on the canvas prompt), Crop… again → the editor opens; Save a copy → the copy is
  the cropped picture, not white. Same with a video: S → toast, allow, S → the PNG is the frame. Set the preference
  back to false.

# Documentation screenshots

Tools that regenerate `docs/images/` from a running SFE on a generated sample library, and check the docs' links.
Node.js 22+, the .NET SDK and Microsoft Edge are needed; no npm packages.

ffmpeg is needed for real screenshots (video thumbnails, durations, trickplay, similar videos). `run.mjs` takes it
from `--ffmpeg <path>`, else the `FFMPEG` environment variable, else `ffmpeg` on the `PATH`; without one it warns and
the video parts come out empty. Where it lives differs per machine: see `agents/local-machine-rules.md`.

```sh
# everything: build, sample library, app on :5093, seed, all screenshots, link check
node agents/tools/docs-screenshots/run.mjs --ffmpeg <path to ffmpeg>

# again after a UI change, reusing the library and database of the last run
node agents/tools/docs-screenshots/run.mjs --ffmpeg <path to ffmpeg> --skip-build --shots-only viewer search
# a step stuck for 3 minutes (no new screenshot, no output) fails the run; screenshots are printed as `  + name.png`
node agents/tools/docs-screenshots/run.mjs --ffmpeg <path to ffmpeg> --stall 3 tags

# working on a scene: the app on the last run's data, until stopped; then run scenes against it
node agents/tools/docs-screenshots/run.mjs --ffmpeg <path to ffmpeg> --serve
SFE_URL=http://localhost:5093/ SFE_LIBRARY=<work>/library node agents/tools/docs-screenshots/shots.mjs files

# links, images and #anchors of README.md, AGENTS.md, agents/docs/ and docs/ (also lists unused images)
node agents/tools/docs-screenshots/check-links.mjs

# after a full run: how much each re-saved image changed (SSIM); --revert puts back those that differ by noise only
node agents/tools/docs-screenshots/changed-images.mjs --ffmpeg <path to ffmpeg> [--threshold 0.995] [--revert]
```

| File | |
|---|---|
| `run.mjs` | The whole run (see its header for the options), watched: each screenshot is printed as it is written, and a step that writes and prints nothing for `--stall` minutes (default 5) is stopped and fails the run; `--shots-only` on a database of an earlier version is refused at once. Work folder: `<tmp>/sfe-docs` by default (build, library, database, caches, `app.log`). Its own scene `update-page` shoots the update page on a copy of the database marked as 1.35.0, served by a second app on the next port (`node:sqlite`); its scene `share-page` shoots the page of a share link on another copy, served in External mode on the port after (shares answer nothing in Local mode), the links made through the API; then, in the owner's browser, the share dialog, the link it made and the lists of links (My account, Administration), the public link settings, and the share dialog of a collection (Share… in its heading) |
| `cdp.mjs` | Minimal Chrome DevTools Protocol driver for headless Edge (env `EDGE` = any Chromium browser, else Edge or Chrome in their usual folders or on the `PATH`): `launch({ width, height, mobile, colorScheme, scrollbars })` (scrollbars hidden unless `scrollbars: true`, which layout bugs need), then `on(method, listener)` (CDP events), `goto`, `eval`, `waitFor`, `click`, `realClick`, `hover`, `drag(from, x, y, { drop })` (a real drag and drop), `type`, `key`, `mouse`, `rect`, `shot(file, clip?)` |
| `make-media.mjs` | The sample library (committed as `tests/samples/library`, which `run.mjs` copies while it matches this script and its helpers: after changing them, run `agents/tools/samples/update-samples.mjs`, see `tests/samples/README.md`): landscape photos drawn on a canvas (various sizes, for HR/LR), WebM clips, audio, duplicates in `Inbox/`, documents. With ffmpeg: 40 s clips, two re-encoded copies for similar videos, an MP3 |
| `make-zip.mjs` | `writeZip(file, entries)`: a zip of stored entries, byte for byte the same at each run (the library's `Documents/Mountain trip.zip`, `visual-check/archive-viewer.mjs`); one of the library's generators |
| `seed.mjs` | On an empty database: setup page shot (after typing the setup code, when it is asked), the administrator (`admin` / `admin-password-1`), trickplay on every 2 s, scan, tags, accounts (`sam`, guest `kids`), a group, schedules; then deletes a tagged file, scans again (a moved file, task history), waits for trickplay and compares similar videos |
| `library-path.mjs` | `libraryPattern(folder)`: the work folder's library path as a pattern, which `seed.mjs` and `mask(b)` replace with `D:\Media` (whatever `--work` is) |
| `shots.mjs` | The screenshots, as named scenes (`node shots.mjs viewer tags`); each scene opens a fresh browser |
| `check-links.mjs` | Link checker (GitHub heading slugs) |
| `changed-images.mjs` | Compares each modified `docs/images/*.png` with its committed version (ffmpeg's SSIM; a size change counts as changed), sorted by hand after: overlays (viewers, editors) and highlight animations score as low as real changes, and a change in the sidebar of a wide shot scores as high as noise; so does a menu entry renamed ("Crop…" → "Edit picture…" scored 0.9985): check the shots whose texts changed before `--revert` |

## Adding a screenshot

1. Add a scene to `shots.mjs` (or a step to an existing one): `session()` gives a signed-in browser, `b.open(url)`
   hides the scan panel, `b.clickTitle('…')` clicks by the button's title (every button has one), `mask(b)` replaces
   the scratch library's path with `D:\Media` before a shot that shows a server path.
   Menus: `b.entry(id)` clicks a menu entry by its `data-entry` id; `b.selectionMore(id)` (the selection bar's ⋯),
   `b.searchOption(id)` (the search box's options), `b.folderMenu(id)` (the ⋯ after the path), `b.keepOrder()`.
2. Per-browser state (search history, theme) lives in `localStorage`: set it in the scene, before `open`.
3. Run only that scene with `--shots-only <scene>`, look at the picture, reference it from the docs page as
   `![What it shows](../images/<name>.png)`, then run `check-links.mjs`.

Shots are 1280×800 (admin pages 1280×900), dark theme; phones 390×844. Keep the sample data neutral (no real paths or
names).

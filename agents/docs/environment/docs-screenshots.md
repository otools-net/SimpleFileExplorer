# Docs screenshots (docs/images/)

Tool: `agents/tools/docs-screenshots/` (how to add a scene: its `README.md`).

- `node agents/tools/docs-screenshots/run.mjs --ffmpeg <path to ffmpeg>` (else env `FFMPEG`, else the `PATH`; this
  machine's path is in `agents/local-machine-rules.md`: [dev-machine](dev-machine.md)) builds into `<tmp>/sfe-docs`, makes the sample library, starts
  the app on :5093, seeds it, takes every shot and checks the links (~6 min); `--shots-only <scene…>` retakes some on
  the last run's data.
- Without ffmpeg, video tiles show an icon and trickplay/similar videos stay empty: always pass it. Edge has no H.264,
  so sample videos are WebM (VP8).
- `--shots-only` after a version bump would meet the update gate (every scene waits): `run.mjs` refuses it at once
  ("belongs to SFE …: run without --shots-only"). Run without it (it reseeds), or run the update
  (`POST api/migration` with `{"code":"doc-screenshots-setup"}`) then `node shots.mjs <scene>`.
- **Watchdog:** `run.mjs` prints each screenshot as it is written (`  + name.png`) and stops a step (seed, shots,
  links) that writes no screenshot and prints nothing for `--stall` minutes (default 5, `0` = never): the run fails
  naming the last screenshot, so a stuck scene is the one after it. Run it in the background and read its output
  instead of waiting on a silent process. `node()` in `run.mjs` is async: a script call without `await` runs alongside
  the next step (a missing one let seeding start before the sample videos existed).
- The last scene (`streams`) can leave its headless Edge alive, so `shots.mjs` never exits (log stops after
  `admin-playback-streams.png`): the watchdog stops it after `--stall` minutes (the images are already written), or
  `taskkill /PID <that msedge> /T /F` and the run goes on.
- After a client change, the run's first build fails once ("build failed": `No file exists for the asset …
  wwwroot\chunk-….js`, the static web assets list still names the previous build's chunks): `run.mjs` builds once
  more by itself. A single-scene run without `--shots-only` still reseeds everything (and re-saves
  `setup-page.png`).
- A full run re-saves every image with tiny pixel changes: `git checkout` the ones whose screen didn't change
  (`changed-images.mjs` scores each one; SSIM alone doesn't decide: look at the borderline ones).
- The connection images (`connection-*.png`, `search-everywhere.png`) are not made by this tool (no Dropbox account
  there): [dropbox-check](../../tools/dropbox-check/README.md#tools) `shots.mjs` takes them on an install with a
  real connection, its account's e-mail replaced.
- `local-only.png` is not made by the tool (its app is set up for this computer): taken by hand by opening a Local
  server through this machine's LAN address (any non-loopback IPv4) in headless Edge.
- The library path shown in shots (setup page, `mask(b)`) is replaced with `D:\Media` by matching the run's own
  library folder (`library-path.mjs`): until 2026-12-23 it matched only paths under `<drive>:\Users\`, so a run with
  `--work` elsewhere showed the machine's path in `setup-page.png`.
- A scene that leaves the admin account changed breaks every scene after it: they all sign in with the password.
  Until 2026-12-23 `passkeys` left its passkey, so every later sign-in asked for it as a second step (`link: 401`,
  `token used: 401`, then "no element" everywhere): undo such changes in the scene, and suspect this first when many
  scenes in a row fail.
- The address alone opens the dashboard (no search box): scenes open `?path=` for the top of the library.
- A scene that fails can leave its headless Edge open, so `shots.mjs` doesn't exit until the stall watchdog stops it.
- `--serve` keeps the app up on the last run's data for working on a scene (`node shots.mjs <scene>` against it);
  most scenes take 10–60 s alone, far quicker than a run.
- `check-links.mjs` checks the links of `README.md`, `AGENTS.md`, `agents/docs/` and `docs/`.

## Gotchas met in the 2.0 work

- The helper `filesReadOnly(b)` (`shots.mjs`) turns the space's Files read-only switch on and answers what puts it
  back: reuse it for shots of what a read-only user sees.
- Scenes can't sign in other accounts: the app runs in Local mode (administrators only). Show what another user sees
  by switching the space's rights for the shot and back (scene `read-only`).
- The scene for `operations-panel.png` is `files` (it calls `operations()` at its end), not `operations`; it
  rewrites the other `files` images with no visible change: keep only those of the step.

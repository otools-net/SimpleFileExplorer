# End-to-end tests (Playwright, phones first)

Code: `tests/e2e/` (how to run: its [README](../../../tests/e2e/README.md)). Rules: [testing](testing.md). What
emulation can't see is checked on real phones by hand ([below](#by-hand-on-real-phones-before-a-release-emulation-cant-see-these)).

- `cd tests/e2e && npm run e2e` builds `Sfe.Api` into `<tmp>/sfe-e2e/build`, copies `tests/samples/library` (plus
  `Many photos/`: 600 copies of a 20 KB photo, made per run), starts the app on :5181 (External mode, SQLite) through
  Playwright's `webServer`, which stops it after; `setup/global-setup.ts` makes `admin` and `sam`, scans, saves their
  sign-ins. `SFE_E2E_SKIP_BUILD=1` reuses the build: ~10 s instead of ~45 s before the first test.
- A git worktree gets its own port and work folder (`tests/e2e/scripts/instance.mjs`, a hash of its path), so e2e
  runs of several worktrees at once don't share a server or a build; `SFE_E2E_PORT`/`SFE_E2E_WORK` still win.
- The full set (2026-12-01): 502 passed, `smoke.spec` on `desktop` failed once (the item menu didn't open) and passed
  three times alone: a flake under load.
- The default worker count (half the cores: 16 here) is fine; `SFE_E2E_WORKERS` is not needed. Every page signs in
  as `admin`, so past 12 open pages the change feed answered 429 (its per-account limit) and random menu, navigation,
  video, viewer and slideshow tests failed (10 of 152 in those five specs, 2026-12-05). The e2e server raises that
  limit through `SFE_E2E_CHANGE_FEEDS_PER_CALLER`, taken only in Development
  ([change-feed](../features/change-feed.md)).
  After: those specs at 16 workers, four runs, no 429; two runs passed, two each had one other load flake
  (`menus.spec.ts:219` scroll moved, `video.spec.ts:138` full screen not left), both passing 10/10 alone.
- Accounts of the global setup: `admin`, `sam` (the specs' shared sessions: never end them everywhere). A test that
  ends sessions or signs in with a second step makes its own account per device and run (`accounts.spec.ts`
  `makeAccount`): the devices run at once, so "sign out everywhere" on a shared account ended the others' sessions,
  and a second-step code works only for a time step after the last one used (four devices waited 30 s each, past
  the test's minute); `fixtures/totp.ts` gives the codes.
- Devices (projects): `android` (Pixel 7, Edge), `android-small` (360 px), `android-slow` (CPU 4× slower, only
  `@timing` specs), `iphone` (WebKit, iPhone 13), `landscape` (800×360: menus are popups, not sheets), `desktop`
  (only `@desktop` specs).
- Playwright 1.64.1 pinned exactly; Chromium is the installed Edge (`channel: 'msedge'`), WebKit is downloaded once
  (`npm run browsers`, ~60 MB in `%LOCALAPPDATA%\ms-playwright`).
- Long press: raw `Input.dispatchTouchEvent` start/end gives no `contextmenu` and a `click` after it (unlike a phone);
  `Input.synthesizeTapGesture` with a duration gives no click but still no `contextmenu` in headless Chromium on
  Windows. `longPress` uses the gesture and dispatches a `contextmenu` (`pointerType: 'touch'`) from the page at
  500 ms: untrusted, so the browser's own menu isn't covered. `harness.spec.ts` checks the sequence.
- WebKit has no long press or swipe in Playwright (no DevTools protocol): `needsTouchGestures` skips those specs
  there. iOS sends no `contextmenu`: the app times the hold itself (`holdStart`), driven on WebKit by `holdLikeIos`
  (pointer events sent from the page: the app's logic, not iOS's own gestures).
- `expectOpensWithin` splits the time at the `click` (browser: a double-tap delay would show here) and at the element
  entering the page (`MutationObserver`; before: the app's script, after: style, layout, paint). Use
  `performance.now()` inside the frame, not the frame's time stamp (it can predate the element). Floors measured by
  `harness.spec.ts` (`baseline`): Chromium 11–19 ms, WebKit 1–3 ms.
- WebKit on Windows paints in software: its absolute timings swing (30–430 ms for the same menu); compare with the
  baseline and Chromium, confirm on an iPhone.
- `about:blank` in the iPhone project lays out 980 px wide and a tap there never resolved: serve a test page from the
  app's origin with `page.route` and a viewport meta (`baseline` test).
- The guard (`fixtures/test.ts`) fails a test on console errors, page errors, CSP violations and 5xx; Edge prints
  `LoadEnclaveImageW failed, error code 577` on its own stderr (not the page's console): harmless.
- `@diagnose` specs (`specs/diagnose/`) measure rather than assert; they skip unless `SFE_E2E_DIAGNOSE=1`.
  `SFE_E2E_TIMINGS=1` prints each `expectOpensWithin` (project | test | split).
- WebKit (Playwright on Windows) sends a tap's `click` to what was under the finger before a scroll that just happened,
  Playwright's own retry scrolls included: use `tapWhenSettled` after scrolling (`fixtures/touch.ts`). Not known for a
  real iPhone.
- WebKit under a full run's load can leave a still button "not stable" for Playwright until the test times out
  (`accounts.spec.ts` on iPhone, 2026-12): `tapSteady` (`fixtures/touch.ts`) taps, and after 5 s of "not stable"
  only makes the same checks itself (visible, enabled, still over two frames, uncovered) and taps with `force`; an
  annotation `tap not stable` marks it. `tapWhenSettled` (so `press`) taps through it. It also takes a tap whose
  stability check never ended (call log stopped at "waiting for element to be visible, enabled and stable": a delete
  dialog's button, `stacks.spec.ts`, 2026-12).
- WebKit (Windows, software painting) under load starves animation frames: 10–15 a second, once 5 in 3 s, while
  timers ran ~30 a second (2026-12). Playwright's "stable" counts frames, so taps waited; `settled` (touch.ts) takes
  an animation frame or 50 ms, whichever comes first.
- WebKit (Playwright 1.64 on Windows) sometimes gives a tap's `click` `shiftKey: true`: no test presses Shift,
  Playwright sends no modifier and the tap's `pointerdown`/`pointerup` have none. The app then does Shift+click: a
  file's link opens a new tab instead of the viewer (design, models, office, stacks), a crumb is left to the browser
  (folder-filter): the "iPhone tile tap opens nothing" flakes (2026-12, up to 13 of 42 in a run, none in others).
  `tapKeys` (fixtures/test.ts) gives a click within a second of a finger's `pointerdown` that finger's keys, in the
  WebKit touch projects, and annotates the test `tap keys`. Not known on a real iPhone.
- The guard ignores "ERROR Error: ResizeObserver loop completed with undelivered notifications." (the browser's
  benign notice that an observer's callback resized what it observes, logged by the app's global error listener;
  WebKit, now and then). A loop that never settles would show as taps never "stable" and a moving page.
- `expectOpensWithin` prints the tap's events when nothing shows (`pointerdown`/`touchend`/`click` targets, the
  element in and out): a `click` on another element than the `pointerdown` means the page moved under the finger.
- `android-slow` (the `@timing` budgets) runs after the other devices, one test at a time (`dependencies`,
  `fullyParallel: false`): under the full run's load its medians crossed 100 ms (107) where alone they are ~70. Alone:
  `npm run e2e -- --project=android-slow --no-deps` (without `--no-deps` it runs every device first).
- Timings swing on a loaded machine (single taps 80–600 ms at 4× CPU): `expectMedianOpensWithin` takes the median of
  5. Budgets per project are ratchets (`MENU_BUDGET` in `reported.spec.ts`); WebKit under the full suite's load ran
  ~1.5× its alone time.
- The setup dismisses its scan's panel in the saved browser states (`sfe.scan.dismissed`): else it shows above the
  listing in every test. The old wait read `isRunning`, which the status hasn't (`state`): it never waited.
- Diagnostics: `menu-trace` (kinds of work, layout objects), `menu-profile` (functions, source-mapped: build first with
  `node scripts/profile-client.mjs`; Playwright's injected `visitNode`, `_shadowRoot`… are its own checks, not the
  app), `sheet-cost`, `listing-cost` (Chromium metrics, what-if CSS).
- `locator.tap()` scrolls its target "into view" first; on a sticky element (the location bar's links) that moved
  the page, and the app then saved that position: tap what a finger sees with `page.touchscreen.tap(x, y)` at its
  box. `filter({ visible: true })` means CSS-visible, not on screen: pick by `boundingBox`.
- A horizontal swipe with nothing to scroll sideways is Chrome's swipe back (overscroll history navigation): in the
  viewer it left the page (`about:blank` in a test: the document gone, `window` globals undefined). Fixed with
  `overscroll-behavior-x: none` while the viewer is open (base/page.css).
- Helpers besides touch and timing: `layout.ts` (`expectFitsScreen`, `expectNothingCut`: controls cut by a box that
  doesn't scroll or past the screen's edge, an ellipsis and a sideways scroller being fine; `expectTapTargets`;
  `expectNoZoomOnFocus`), `viewport.ts` (`setAddressBar`, `openKeyboard` + `expectFocusedFieldShown`, `turn`,
  `setSafeArea` + `expectClearOfInsets`), `touch.ts` `pinch` (Chromium). `expectOpensWithin` lists long tasks
  (Chromium's `longtask`) in its report line.
- Every phone test that passes ends with a layout check of the screen it is on (`finalLayout`, fixtures/test.ts):
  `expectFitsScreen`, `expectNothingCut`, `expectTapTargets`. A test ending on a state made on purpose opts out with
  `test.use({ layoutCheck: false })` and a comment saying why. Its first run found 18 px file names, 22 px tags and
  others: coarse-pointer rules (`@media (pointer: coarse)`) make them 24 px.
- Tests share one server and one administrator: what one test starts (a scan, by an extraction) shows in the others'
  pages. A long press failed once in the full run as a scan's panel pushed the listing (fixed in the app, listing.spec.ts).
  A held finger (`holdLikeIos`) ends when the page scrolls, and a panel coming in does: tests a panel would disturb call
  `quietScans(page)` (fixtures/test.ts: the scan status answered as idle) before the page opens.
- Toasts reach every page of the shared administrator (another test's sync job done, file deleted): one lying over
  the element took `holdLikeIos`'s press (sent to what is under the point), and the hold opened nothing
  (`tags.spec.ts`, `menus.spec.ts` under load). The gesture helpers wait until the element is what a finger at its
  centre touches (`uncovered` in fixtures/touch.ts), as `tap` does; `harness.spec.ts` checks it.
- An element covered where it is (the landscape location strip over a tall tile's centre) is scrolled to the middle
  of the screen by `uncovered`, which then waits 200 ms without a scroll (a scroll ends a held finger).
- Playwright's `tap` on a covered element scrolls the page to reach it: a test measuring the scroll waits for its
  target first (`uncovered`), else it measures the test's scroll (`menus.spec.ts` "after a menu": 218 px, landscape).
- The guard forgives 404s of other tests' scratch folders (a page listing `Scratch` shows them coming and going) and of
  the test's own once its teardown removed it (scratch is torn down before the guard ends): `scratchState`.
- Other tests' background tasks (sync runs) end with an 8 s toast in every admin page, over the selection bar, tiles
  and chips: taps waited 16 s for them, holds gave up. Gesture specs that check no toast call `quietToasts(page)`
  before the page opens (menus, the tag chip, trickplay), as `quietScans` (fixtures/test.ts).
- WebKit reports a request cancelled by leaving the page (`page.goto` while the sidebar's trash count loads) as a
  page error "… due to access control checks": the guard forgives it only when the page navigates within the second.
- `expect.poll` ends at once when its function throws: read files with a fallback (`existsSync`), a save's
  `File.Replace` leaves a moment without the file on Windows.
- A tile's ⋮ tapped right after Playwright scrolled it into view can be covered by the compact location bar the scroll
  brought in: `tapWhenSettled` (files.spec.ts' menu helpers).
- `page.clock.install()` before the page loads, then `page.clock.runFor(31_000)`, runs the app's 30 s polls at once.
- The keyboard is emulated by a shorter viewport (as `interactive-widget=resizes-content`); Chrome and Safari shrink
  only the visual viewport, which no test can do: the real one is on the by-hand list.
- Safe areas: `Emulation.setSafeAreaInsetsOverride` works in this Edge (`env(safe-area-inset-*)` takes the values;
  `expectClearOfInsets` checks that first); WebKit in Playwright has no equivalent (skipped).
- No mouse in phone specs: `harness.spec.ts` fails on `.click(`, `.dblclick(`, `.hover(`, `mouse.*(` in specs and
  fixtures unless the line ends with `// mouse: <why>` (the desktop project's branch).
- A spec on phones and the desktop acts with `press(page, locator)` (fixtures/touch.ts): `tapWhenSettled` on a touch
  screen, a click on the desktop. A drag by finger is `swipe` (Chromium only); WebKit has none, and pointer events
  sent from the page can't be captured (`setPointerCapture` throws): `picture-editor.spec.ts` drags with the mouse
  there, saying so.
- The end of a task is told to the account that started it, in all its pages (by design: notifications.md). A spec
  starting tasks over and over signs in as its own server administrator (`signInAsOwnAdministrator`,
  `fixtures/accounts.ts`): `similar-pictures.spec.ts` as `admin` (a search every 2 s, 5 devices) flooded the other
  tests' pages with "The search for similar pictures is done." (2026-12-07), covering taps (`picture-editor.spec.ts`
  read `.toast` and failed). Specs that tap and check no toast still call `quietToasts` in a `beforeEach`.
- ffmpeg (`@ffmpeg` specs): `paths.ts` finds it once (`SFE_E2E_FFMPEG`, else `SFE_TEST_FFMPEG`, else `ffmpeg` on the
  PATH); the config sets `SFE_E2E_FFMPEG` for the server and the workers. With it the server gets `FfmpegPath` and
  trickplay of `Videos/Timelapses` only (1 s frames); without it the specs skip. CI installs it for every run: without
  it the server makes no thumbnails, and the quick set's share specs wait for pictures that never load (v2.1.0-rc.1).
- WebKit on Windows plays no WebM and no MP3 (an iPhone plays MP3): video and audio specs skip there when the app shows
  its "can't play" message.
- `@a11y` (`a11y.spec.ts`): axe-core's WCAG 2.2 A/AA rules on the main screens, once per run (android); serious and
  critical fail, the others are listed in the report (annotations `a11y <screen>`).
- The guard lets one console error through: a 404 of a video's trickplay description (`api/trickplay/files/…`, not a
  `sheet=`), the app's "not made yet" (only with ffmpeg); a failed load's message carries its address.
- Service workers are blocked in every spec (`serviceWorkers: 'block'` in the config: `page.route` doesn't see what a
  worker answers); `pwa.spec.ts` allows the app's ([pwa](../features/pwa.md)).
- `npm run typecheck` in `tests/e2e`: Playwright strips the types without checking them.
- The suite's server has no connection (the fake provider lives in `tests/Sfe.Tests`): a spec about connections
  answers `api/v1/config` (patched: `connections`, the right `connections.use`), `api/v1/connections` and their routes
  itself with `page.route` (`everywhere.spec.ts`); a 4xx it makes on purpose is logged by the browser, so the spec
  lists it in `allowedErrors`.
- WebKit (Windows) gives a page reloaded by Back `history.state` null (Chromium: the state written before leaving), so
  listing positions saved there are lost; `navigation.spec.ts` marks it `fixme` on WebKit until checked on an iPhone.

## Decisions and findings (the mobile e2e epic, 2026-10)

- Started from phone reports: *select an item, open its menu: the bar at the bottom jumps, and the menu doesn't open
  at once*. Both have failing-then-passing scenarios in `reported.spec.ts` (android, iphone, `android-slow`).
- The menu was late because of the app: its render measured the sheet (`ContextMenu.place`, a forced layout) and
  moved the focus into it. Sheets aren't measured, a finger's menu isn't focused ([context-menu](../features/context-menu.md)).
  At 4× CPU ~70 ms median (budget 100), WebKit ~150 ms alone (budget 350). Further work (building the menu on
  `pointerdown`) only if real phones still feel it.
- The bar jump wasn't reproduced in a fixed viewport (steady within 1 px everywhere). The suspect, a sheet's
  `html { overflow: hidden }` bringing back Android Chrome's address bar, is fixed (touch screens leave the root
  alone); confirming it on a phone is in the by-hand list below.
- Real-phone checks were closed with the user on 2026-10-30 (no session with the agent): what they would look at is
  the by-hand list below.
- Fix the cause wherever it is: when CSS alone can't fix a phone bug properly, change templates, components or
  services. Each fix keeps its failing-then-passing e2e test.
- Tap targets: a test fails under 24 px (WCAG 2.2 AA), lists those under 44 in the report.
- Kept in `agents/tools/visual-check/`: `phone-sheets.mjs` and `context-menus.mjs` check desktop scrollbars and right
  clicks, which this suite doesn't emulate.
- Not tested here: the setup page (the suite's server is set up before the first test); Back on a modal dialog (the
  browser's own).

## Running it in the work

- How long the quick set and the whole suite take on the machine at hand: `agents/local-machine-rules.md`.
- CI: `.github/workflows/e2e.yml`, the quick set on pushes to `edge`, `pre-release` and `feature/**`, everything on
  `main` and by hand; failures keep
  the report, traces and app log as the run's artifact. CI retries a failed test once (`retries` in the config).
  `runner.temp` can't be used in a job's `env:` (GitHub refuses the whole file): the work folder is set by a step
  writing to `$GITHUB_ENV`; `${{ runner.temp }}` is fine in a step's `with:`.
- CI is Linux: Playwright's Chromium (not Edge), Linux WebKit, Linux fonts. A failure seen only there is reproduced
  with `agents/tools/e2e-linux/` (WSL, [README](../../../agents/tools/e2e-linux/README.md)). Found by its first full
  run (2026-10-30): wider fonts overflowed rows that just fit on Windows (a grid's `auto` column grown to a toolbar,
  a flex item's min-content of an unbroken folder name, a 12 px select 23 px high); WebKit there plays WebM and MP3,
  so the iPhone's video and audio specs run (they skip on Windows).
- WebKit in Playwright has `requestFullscreen` but never grants it; an iPhone has no element fullscreen at all (the
  app calls `webkitEnterFullscreen`, the system's player): the fullscreen spec skips on WebKit, checked by hand.
- `<audio controls>` is the browser's own bar: WebKit's differs per platform (Linux: "back 15 s" first, then Play), so
  a tap at Play's place is Chromium's only.
- After `setViewportSize`, an overflow row measures itself again a moment later (ResizeObserver): a test ending just
  after a resize waits for it (`expect(() => expectNothingCut(...)).toPass()`), else the final layout check races it.
- Flaky tests: no fixed sleeps outside the measuring helpers; a test failing twice in a week without a change is
  fixed or marked `test.fixme` with the reason and a line in this note, never deleted silently.
- `test.fixme` / `test.skip` always say why (a browser that can't, a width where it doesn't apply).

## By hand on real phones (before a release; emulation can't see these)

- Android Chrome and an iPhone, on a library of a few hundred photos, scrolled down so the address bar is hidden:
  select an item (long press on Android, its box on iPhone), open its ⋮ menu: the bar at the bottom stays, the
  address bar stays hidden, the menu opens at once; a dialog (Rename) the same.
- The on-screen keyboard: Rename, search and tags fields stay visible above it, their buttons reachable; no zoom.
- The viewer: swipes between photos (never back a page), pinch on a picture, a tap around it (stays open), Back
  (closes it), a video's Play, full screen and turning the phone; a PDF and an EPUB by finger.
- Back on the iPhone after leaving SFE for another site: the listing comes back where it was (WebKit on Windows loses
  it, `navigation.spec.ts`).
- The home indicator and notch (safe areas): nothing under them in portrait and landscape.

## Possible next steps (not planned)

- Phones on the local network: `tests/e2e/scripts/server.mjs` binds `localhost` only; a host option (e.g.
  `SFE_E2E_HOST=0.0.0.0`, Windows firewall rule) would let real phones open the suite's app. Plain `http` there has no
  secure context (clipboard, service workers): not the app's fault.
- Timing on a real Android: Chrome remote debugging (`chrome://inspect`), Performance panel around the tap on ⋮;
  compare with `android-slow` (~70 ms median at 4× CPU).
- Playwright's experimental Android support (`_android`, a real phone over adb) for the `@smoke` set.
- Visual comparisons (`toHaveScreenshot`) for sheets and bars, once the layout is stable.

## Gotchas met in the 2.0 work

- A failure's folder (`<tmp>/sfe-e2e/results`) is rewritten by the next run: copy it before running again.
- `landscape` (800 × 360) gets the wide layouts (admin page, help at > 760 px): a spec on phones that needs the
  phone layout locates both places or checks which one shows.
- Specs opening `./` (the address alone) get the listing only because the library's start page is set to
  `root`; a docs-screenshots scene opens `?path=` for the same reason: a new one does the same.

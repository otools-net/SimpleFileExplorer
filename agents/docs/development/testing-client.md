# Client test gotchas (Vitest + jsdom)

Rules and helpers: [testing.md](testing.md). Code: `src/Sfe.Web/src/testing/setup.ts`, `fakes.ts`.

- Module-level state (signals of `formats.ts`: `setPlaceFormatsOnly`, `setFlashMovies`; `setArchives` in
  `archive-files.ts`, `setTextExtensions` in `text-files.ts`, all re-exported by `formats.ts`) is shared by
  the spec files of a worker too: a spec that reads it resets it in `beforeEach`. `formats.spec.ts` failed "now and
  then" (Flash, archives: expected null) because a connection spec had left `placeFormatsOnly` on.
- Angular runs Vitest with `isolate: false`: a worker's spec files share globals (window, storage, prototypes) and
  `src/testing/setup.ts` runs again for each file; which files share a worker varies per run, so a leak fails "only
  sometimes". setup.ts must replace what it installs (a `??=` IntersectionObserver once made `intersect()` miss every
  observer), clears storage before each test and restores `isSecureContext`, `scrollY`, `navigator.clipboard`,
  `document.execCommand`: add any other global a spec redefines to its `patchedGlobals`.
- Specs run in a zoneless TestBed: `await settle(ms)` lets timers, promises and change detection run. It waits on a
  real timer, so it hangs under `vi.useFakeTimers()`: use `vi.advanceTimersByTimeAsync` + `fixture.detectChanges()`
  there.
- An `async` helper must not return the promise under test (it gets awaited): wrap it, `{ result }`.
- jsdom sanitises `type=number` values (`' 300 '` becomes `''`), resets `cancelBubble` after dispatch, and has no modal
  `<dialog>`, `matchMedia`, `IntersectionObserver` or `isSecureContext`: `setup.ts` adds stand-ins, driven by
  `setMediaQuery` / `intersect` from `fakes.ts`.
- jsdom doesn't implement `HTMLMediaElement` `play`/`pause`/`load`: `video-player.component.spec.ts` stubs them on the
  prototype and calls `TestBed.resetTestingModule()` before `vi.restoreAllMocks()` (the player pauses on destroy).
- Tag picker press flags: see [tags.md](../features/tags.md).
- One spec file: `npm test -- --include src/app/account/account.spec.ts`; plain `npx vitest run` fails (no Angular
  build: `history is not defined`).
- Every spec file failing with "Vitest failed to find the runner" (no test run): the folder was reached with a
  lower-case drive letter (`c:\workspace\…`, VS Code's); run from `C:\…` (`agents/tools/tests/run.mjs` does it,
  [README](../../tools/tests/README.md)).
- Use dotless host names in specs ([fully-local.md](fully-local.md)).
- Settings schema field order is read by a backend test: see [settings-new-key.md](../features/settings-new-key.md).
- CodeMirror runs in jsdom with the real editor; `setup.ts` stubs `Range.getClientRects`/`getBoundingClientRect`,
  which it calls a frame after a change (else an unhandled "getClientRects is not a function" fails the run).
- `confirm` (unsaved changes) is jsdom's "not implemented" stub returning nothing: spy on `window.confirm` in specs.
- An `<iframe>` with a `src` logs jsdom's "Not implemented: navigation to another Document": harmless (the Flash
  view's `flash-player.spec.ts`); its `contentWindow` exists, and a message "from it" is a `MessageEvent` dispatched on
  `window` with `source: frame.contentWindow`.
- Module-level state of `formats.ts` and its parts (`setArchives`, `setTextExtensions`, `setFlashMovies`, set by `loadConfig`) lives
  on between spec files of one worker: a spec asserting the "off" state sets it first (`setArchives(null)`), else it
  fails only in some orders.
- Every suite failing with "Vitest failed to find the runner" and "no tests", from Git Bash: the shell entered
  the folder as `/c/workspace/…`; `cd C:/workspace/SimpleFileExplorer/src/Sfe.Web` (or PowerShell) and the same
  code passes (checked 2026-11-13, both ways several times). It came and went with the shell's path form, which
  first looked like a flaky run.
- `npx vitest run` alone lacks the Angular setup (`window is not defined`); run specs with `npm test`, from
  `C:/workspace/…` in Git Bash (see above). A TypeScript error of a spec or a component shows as `X [ERROR]` lines
  above the failed suites.

## Gotchas met in the 2.0 work

- A widget that polls (the dashboard's `scan`) is tested with `vi.useFakeTimers({ shouldAdvanceTime: true })`: plain fake
  timers hang `settle()` (it waits on a `setTimeout`).
- A spec of a page whose parts load by dynamic import (the dashboard's cards) waits with `vi.waitFor` until they
  show: `settle()` was enough alone, not in the full run.
- A spec spying on `ToastService.show` for a message shown with `toasts.success` / `warning` sees a second
  argument (`{ level }`): spy on `success` / `warning` instead.
- Client specs that drive `UploadQueue` call `instantDigests()` (`testing/fakes.ts`): Node's `crypto.subtle`
  answers after `settle()`.
- `formats.spec.ts` failed 3 tests once in a full `npm test` (EPUB, Flash and archive formats found null), passing
  alone and in the next full run (2026-11-30): run the suite again before looking for a cause.

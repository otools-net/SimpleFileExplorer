# Installed app (PWA): manifest, service worker, share target

Code: client `public/manifest.webmanifest`, `public/icons/` (made by [pwa-icons](../../tools/pwa-icons/README.md)),
`src/index.html` (manifest, apple-touch-icon, `theme-color`), `src/sw.ts` (the worker, a classic script compiled by
`tsconfig.boot.json` like `theme-boot.ts`), `core/browser/installed-app.ts` (registration, `beforeinstallprompt`),
`core/browser/received-inbox.ts`, `files/received/received-page.component.*` (route `received`), Install SFE in
`library/topbar/main-menu-list.component.*`, `styles/received.css`. Tests: `sw.spec.ts`, `installed-app.spec.ts`,
`received-page.component.spec.ts`, `session-actions.spec.ts`; e2e `pwa.spec.ts`. User docs:
[phones](../../../docs/user-guide/phones.md) (`phone-install.png`, `phone-received.png`: scene `phones`). Epic step
E7 (2026-12-06). No server change.

## Decisions

- **Hand-written worker, not `@angular/service-worker`** (MIT, but): its navigations are cache-first (the old build
  shows until a second load after an upgrade, against the update page), it can't take the share target's POST
  without a custom worker around it, and it would be a new package to download. Ours is ~200 lines, 0 kB of the
  first download (`sw.js` is fetched by the browser apart).
- **No server setting to turn it off**: the worker answers only the app's own files, the page network-first, so it
  can't keep anyone on an old build or show stale data. If one is ever needed, a release ships a `sw.js` that
  unregisters itself (browsers fetch `sw.js` past the HTTP cache: `updateViaCache: 'none'`).
- Registered after bootstrap, only in a secure context (https or localhost: browsers allow no worker elsewhere); a
  refusal (private window, policy) is silent.
- The manifest is static: name "Simple File Explorer" / "SFE". E10 (branding) may serve it from the server with the
  server's name; keep `id`, `start_url`, `scope` relative (`./`: virtual directories).
- iOS: no `beforeinstallprompt` and no share target; Install SFE there links to the help's steps
  (`addsToHomeScreen`: iPhone/iPad, an iPad saying Macintosh with touch points, not `navigator.standalone`).

## What the worker answers (`shellPart`)

- Only GETs of its origin under its scope; anything else isn't answered (`respondWith` not called): the browser goes
  to the server as without a worker. Chromium's static routes (`addRoutes`, install) send `api/*` and `dav/*` past
  the worker entirely.
- **page**: a navigation one level deep (the app's routes are; `api`, `dav`, `openapi`, `share-target` excluded):
  network first, kept as the scope's URL only when 200, basic, not redirected, `text/html`, no `no-store`; the kept
  page only when the network fails. A navigation with a `/` (a file in a tab, `flash/player.html`) is the server's.
- **hashed**: `(chunk|main|polyfills|styles|worker)-<8>.(js|css)` (clean-output.mjs's names) and
  `media/<font>-<8 upper>.woff2?|ttf`: cache first.
- **static**: other top-level `js|css|svg|png|webmanifest` and `icons/*.png` (no query, not `sw.js`): network
  first, cache when offline.
- Never: `api/` (config, files, thumbnails, trickplay, the help's pages, public shares' data), `dav/`, `openapi/`,
  `pdfjs/`, `flash/`, other origins, POSTs. `sw.spec.ts` fails if any is answered or kept.
- A page that differs from the one kept is a new build: the whole shell cache is emptied, the page kept, and what it
  loads (`src=`/`href=` of top-level files) fetched. Lazy chunks are kept as they are loaded.
- Cache names: `sfe-shell-v1` (bump the number to drop everything; activation deletes other `sfe-shell-*`),
  `sfe-share-inbox`. Install `skipWaiting`, activate `clients.claim`: safe because nothing is cache-first but
  content-named files. No navigation preload: it would fetch a file opened in a tab twice.

## Share target (Android)

- Manifest `share_target`: POST `share-target`, multipart, `files` (`*/*`). The worker (`receiveShare`) puts each
  file in `sfe-share-inbox` as a response (`X-Sfe-Name` URI-encoded, `X-Sfe-Modified`), replacing earlier ones, and
  answers 303 to `received` (`received?failed` if it couldn't: quota). Nothing goes to the server.
- `received` loads the config (401 → sign-in with `return=/received`; the files wait), reads the inbox, proposes the
  home folder (`HomeFolderService`) in a `FolderBrowser`; Upload here needs `files.upload` there
  (`browser.allows`), navigates to the folder and hands the files to `UploadQueue.add(files, target, null)` (resumable,
  names taken asked in the listing's panel), then forgets the inbox. A visitor gets Sign in; an account without the
  right is told why; Discard forgets.
- `SessionActions.signOut` forgets the inbox (`forgetReceived`); the shell cache holds nothing personal and stays.

## Tests and traps

- The worker runs in Vitest on fakes (`testing/fake-caches.ts`, `fetch` stubbed, `self.registration`): Node's
  `Request` refuses `mode: 'navigate'`, so specs pass plain objects; a `Response` made by hand has type `default`,
  the spec sets `basic`.
- e2e: `serviceWorkers: 'block'` for every spec (page.route doesn't see what a worker answers), `allow` in
  `pwa.spec.ts`, Chromium only for the worker (offline load, upgrade replacing the kept page, share target posting a
  form). Offline, the guard needs `allowedErrors: /ERR_INTERNET_DISCONNECTED/`.
- `index.html` is served without `no-store` (MapStaticAssets), so it is kept.

## To check on a real phone (left to the owner)

- Android Chrome over https: Install SFE in the ⋮ menu, the icon (maskable) and the standalone window; the bar's
  colour in light and dark; SFE in the share sheet for photos and a video; the folder picker, upload, the listing
  after; signed out (sign in, back to the page); airplane mode: the app opens and says the server can't be reached.
- After a server upgrade: the next open shows the new version (the update page if due), not the old one.
- iPhone Safari: Install SFE opens the help's steps; Add to Home Screen gives the icon (`apple-touch-icon.png`) and
  the standalone window; the app starts and signs in.
- Under a virtual directory behind a proxy (`/sfe/`): the worker's scope, the manifest's start URL, the share target.

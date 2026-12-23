# Building (client + server)

Code: `src/Sfe.Api/Sfe.Api.csproj` (targets), `src/Sfe.Web/package.json`, `angular.json`, `tsconfig.boot.json`,
`build/`. Packages: [portable-build.md](portable-build.md).

- The client is built by MSBuild targets in `Sfe.Api.csproj` (`SfeWebInstall`: `npm ci` when `node_modules` is
  missing; `SfeWebBuild`: `npm run build`, skipped while `wwwroot/index.html` is newer than `src/Sfe.Web/src`, `public`
  and `*.json`; `SfeWebContent` re-reads `wwwroot` as `Content`, since the file names carry content hashes).
- **`wwwroot` holds only the current build's files** (owner's rule): `npm run build` ends with
  `src/Sfe.Web/clean-output.mjs` (npm `postbuild`), which removes the hashed top-level files (`chunk-*`, `main-*`,
  `polyfills-*`, `styles-*`) that `index.html` no longer reaches, before MSBuild collects `wwwroot`. A full
  `ng build` empties the folder anyway; the script covers builds that don't. Some 200 `chunk-*.js` of one build are
  normal (lazy routes, viewers, CodeMirror languages): `node src/Sfe.Web/clean-output.mjs --dry-run` tells. After a
  test run, `wwwroot` must not hold stale chunks: run the script if a build was stopped half way. Never clean
  `wwwroot` while a `dotnet build`/`test` runs, nor between its client build and its run.
- After `npm install <pkg>`, commit `package-lock.json` (`npm ci` needs it).
- `src/theme-boot.ts` is not in the Angular bundle (that runs after first paint) and must stay a script (no
  import/export): `npm run boot` (`tsc -p tsconfig.boot.json`) compiles it to `out-tsc/boot/theme-boot.js`, which
  angular.json copies next to `index.html`. `npm run build`/`start`/`watch` run it first (npm `pre*` scripts); a bare
  `ng build` without it ships no theme script.
- `npm start` (`ng serve`) proxies `/api` and `/openapi` to `http://localhost:5080` (`proxy.conf.json`): run the API
  alongside for live-reloading client work.
- The build scripts test (`dotnet test` + the client's `npm test`), publish, package and smoke-test. AppImage tools are
  downloaded once into `artifacts/tools`; offline, put them there or set `APPIMAGETOOL` / `APPIMAGE_RUNTIME`.
- `StaticWebAsset ... No file exists for the asset ... main-XXXX.js` during `dotnet build/test`: the client was rebuilt
  with a new hash mid-build; build again.
- User's app running → locked DLLs: build/test with `--artifacts-path <scratch dir>`, don't stop it. There,
  `TheShippedChangelogHasTheRunningVersion` fails (it finds `CHANGELOG.md` from the output folder): run it alone
  without.
- The initial bundle budget is 600 kB (warning only): [client-routes.md](../architecture/client-routes.md).
- `ng build --configuration development` writes an unminified client into `src/Sfe.Api/wwwroot`, whose Angular
  comments hold sample URLs (cloudinary, imagekit): `WebClientHasNoExternalResources` then fails. Rebuild with `npm run
  build` (or `dotnet build`) before `dotnet test`.
- After a client change, the next `dotnet build`/`dotnet test` fails once in `DefineStaticWebAssets` ("No file exists
  for the asset … wwwroot\chunk-….js"); run it again. A `dotnet test | grep Passed` then prints nothing at all: look
  for `error` too, or read the tail.

## Tests and the client build

- Don't run `npm test` and `dotnet test` at the same time: the client build rewrites `wwwroot` under the server's
  build ("No file exists for the asset").
- The Angular build fails when started from a path through a junction or symbolic link to another drive (`C:\x` ->
  `D:\x`): Node resolves the real paths, `ng build` mixes both drives ("not found in TypeScript compilation",
  `C:\...\Sfe.Web\D:\...` ENOENT). `build/build.ps1` resolves its real path first; run other builds from the real path.

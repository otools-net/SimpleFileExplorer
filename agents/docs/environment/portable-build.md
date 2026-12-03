# Portable build and packages

Code: `build/build.ps1`, `build/build.sh`, `build/portable/appsettings.json`, `build/windows/`, `build/linux/`,
`src/Sfe.Api/PortableBuild.cs`, `BrowserLauncher.cs`, `WindowsServiceSetup.cs`.

- `-p:SfePortable=true` = self-contained single file + `build/portable/appsettings.json` + `SfePortable` assembly
  attribute, which makes `PortableBuild` use the exe folder as content root (an explicit `--contentRoot` wins: the
  AppImage's `AppRun` passes `~/.config/sfe`).
- `src/Sfe.Api/data/` is never published.
- The user docs (`docs/`) are inside `Sfe.Api.dll` (the help: [help](../features/help.md)): no file to copy.
- `build.ps1` publishes linux-x64 on Windows; only `appimagetool` and the smoke test run in WSL; the AppDir is built
  under `/tmp` (files on `/mnt/c` all look executable).
- Smoke tests: start the package on a temp library, check version, client (`<sfe-root` + its hashed `main-*.js`),
  browse, scan, search, data folder. Portable builds open the browser (`BrowserLauncher`, `Sfe:OpenBrowser`): smoke
  tests pass `--Sfe:OpenBrowser=false`.
- `build/windows/*.cmd` (install-service / uninstall-service) are published in the win-x64 package; `.cmd` files are
  CRLF ([line-endings.md](line-endings.md)).
- `--no-tests` / `-NoTests`: no tests at all (= skip tests + skip smoke test), for a quick package.
- CI: `.github/workflows/docker-image.yml` runs `build.sh --target linux --skip-tests` (ubuntu) and
  `build.ps1 -Target windows -SkipTests` (windows, Windows PowerShell) on a version tag, after its `test` job, and
  attaches both packages to the GitHub release ([versioning-and-changelog](../development/versioning-and-changelog.md)).
- Scripts committed from Windows have no executable bit (`100644`), and WSL on `/mnt/c` hides it (every file looks
  executable): the first CI run failed with "Permission denied" on `make-appimage.sh` (2026-12-03). `build.sh` calls
  its scripts through `bash`; a new script run directly on Linux also gets `git update-index --chmod=+x <file>`.
- Version in package names: [app-version.md](../architecture/app-version.md).

# Installation page (root, Urls, ffmpeg, "use https only" from the web)

Code: `src/Sfe.Api/Maintenance/InstallationSettings.cs`, `Security/InstallChecks/InstallationAccess.cs`,
`Endpoints/` (installation routes); client `src/app/account/` (`InstallationForm`, also System › Installation),
`src/app/shared/` (`FolderPicker`).

- `api/installation/check` (code, rate-limited; no code for a new install on the server's own computer:
  [local-start.md](local-start.md)) answers a token (`InstallationAccess`, data protection, 1 h, hash of
  the code) sent in `X-SFE-Installation` to `GET|PUT api/installation` and `GET api/installation/folders` (all
  `AllowAnonymous`, open before the setup: `RequestGuard` and `TenantMiddleware` let `/api/installation` through).
- `PUT` writes only changed keys and reloads the file's provider; a new root or ffmpeg runs
  `TenantRegistry.RestartAsync` (the libraries read both once), a new `Urls` answers `restartRequired`.
- `Field` reports a key as locked when a provider after the file gives it
  ([config-files.md](../architecture/config-files.md)).
- Once an administrator exists, every installation route (`check` too) also needs a signed-in server administrator
  (`InstallationAccess.CheckVisitorAsync`: 401 / 403); a bad token stays 401. The code alone must never run programs.
- `Ffmpeg.Find` also accepts ffmpeg's folder (or its `bin`); `Save` then refuses a file not named `ffmpeg[.exe]`
  (`Ffmpeg.IsFfmpegName`) or inside a library root (the configured root and every tenant's).
- The mode (`Sfe:Mode`) is a key of the file too, with its own rules: [server-modes.md](server-modes.md). On an
  External server `Field` also reports the root and ffmpeg locked (configuration only).
- **Use https only** (`Sfe:Security:RequireHttps`, plan step 1.4): offered on External servers outside the setup,
  saved as `True` / `False` (`bool.ToString`, as JSON booleans read; compared with `GetValue<bool>`), never set by
  SFE itself. Read at start (cookie policy, HSTS): `restartRequired` also when it differs from the start's value.
  A security option editable from the web only here, behind the setup code and a signed-in server administrator.
  After the restart a client on plain http no longer sends the cookie (tests sign in over `https://localhost`).
- **Name on the network** (`Sfe:LocalName:Enabled`, `Sfe:LocalName:Name`): offered on External servers listening on
  the network, outside the setup; read at start ([local-name](local-name.md)).
- Only the allow-list `InstallationSettings.Keys` (library root, `Urls`, ffmpeg path, mode, https only, local name) is
  writable
  here, into
  `data/installation.json`, behind the setup code: never as `EditableSettings`
  ([settings-new-key.md](settings-new-key.md)).

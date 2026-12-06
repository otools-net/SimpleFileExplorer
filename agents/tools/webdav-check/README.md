# WebDAV check with real servers

The suites never call a WebDAV server (`FakeWebDav`). Two checks with real ones:

## Automated: two servers in Docker (`run.sh`)

```sh
bash agents/tools/webdav-check/run.sh          # Git Bash; Docker Desktop started first
bash agents/tools/webdav-check/run.sh --keep   # leaves the servers up (then: docker compose -f … down -v)
```

- Starts **Apache mod_dav** (`apache/`, Debian `httpd` image: the Alpine one lacks the DBM driver mod_dav's locks
  and properties need) on `https://localhost:8441/dav/` and **rclone**'s server (Go's `x/net/webdav`) on
  `https://localhost:8442/`, both signing in `ann` / `pass word:1`, files in 64 MB tmpfs mounts, 96 MB of memory
  each; a self-signed certificate made once with openssl in `%TEMP%/sfe-webdav-certs`.
- Runs `WebDavLiveTests` (Sfe.Tests, category `LiveWebDav`) against each through `run.mjs`, then removes the
  containers. Light by design: six tests, files of a few kB and one of 3 MB, each in a folder of its own removed
  after; about 25 s per server. The tests are inconclusive without `SFE_TEST_WEBDAV_ADDRESS`; they trust only the
  certificate named by `SFE_TEST_WEBDAV_CERT` and skip the private-address check (their own transport).
- Against another server (a NAS): `SFE_TEST_WEBDAV_ADDRESS`, `SFE_TEST_WEBDAV_NAME`, `SFE_TEST_WEBDAV_PASSWORD`
  (and `SFE_TEST_WEBDAV_CERT` for a self-signed one), then `run.mjs dotnet -- --filter
  FullyQualifiedName~WebDavLiveTests`. It writes and deletes a `sfe-live-…` folder there.
- `COMPOSE_BAKE=false`: compose's bake build asks for file-system grants on Windows and stops.
- Afterwards, free the machine: `docker image rm sfe-webdav-check-apache rclone/rclone:1.68.2`,
  `docker desktop stop`, `wsl --shutdown`.
- What it found the first time (2026-11-29), now in the fake too: rclone answers `201` to a `MKCOL` of a folder
  already there (SFE asks first); Apache redirects a folder asked without its `/` with escapes in lower case
  (`%c3%a9`), which `Uri` equality took for another address.

## SFE's own network drive: rclone against a running SFE (`sfe.sh`)

```sh
bash agents/tools/webdav-check/sfe.sh          # Git Bash; Docker Desktop started first
bash agents/tools/webdav-check/sfe.sh --keep   # leaves the scratch folder (library, database, logs) in %TEMP%
```

- Builds SFE without its client (`--artifacts-path` in a scratch folder, so a test run's DLLs are not locked), starts
  it on `http://localhost:5791` (`SFE_CHECK_PORT`) with a scratch library and SQLite database, `Sfe:WebDav:Enabled`,
  sets up `admin` through `api/v1/setup` and makes an access token through `api/v1/me/tokens`.
- Then rclone (`rclone/rclone:1.68.2`, vendor `other`) in Docker reaches it at `host.docker.internal` (Docker
  Desktop forwards it to the host's loopback: SFE listens on `localhost` only, no firewall prompt) and checks
  `lsjson -R` (every item, the hidden one too, sizes), `cat`, `copy` (same bytes) and that the account's password is
  refused. About 40 s with the build; prints `ok` / `FAIL` per check, exit 1 on a failure.
- First run 2026-12-06 (F1.1): everything passed. rclone lists folders with depth 1 only (no `Depth: infinity`).
- Writes (F1.2): `rclone sync` of a local folder into `Synced/` then `rclone check`; a second sync after a file
  changed, one removed and one added, checked, the library's bytes and the removed file compared on the disk; then a
  `sync` back out into a local folder, checked. About 60 s with the build. First run 2026-12-06: everything passed.
  rclone sends its `MKCOL`s of a path at once: one 201, the others 405 (as the RFC says), which rclone takes.
- `--davfs2` (locks, F1.3): `davfs2.sh`, sourced, mounts the drive with davfs2 1.7.3 in a privileged `alpine`
  container (`apk add davfs2` downloads it each run), writes a new file, edits it, renames it, makes a folder and
  deletes a file through the mount, unmounts, and compares the library. davfs2 locks every file it writes (LOCK, PUT
  with `If` and `If-Match`, UNLOCK). First run 2026-12-06: everything passed once the recorder kept `Host`.
- `--record <folder>`: rclone and davfs2 reach SFE through `record.mjs` (on the port after SFE's), which writes
  `rclone.json` and `davfs2.json` there: method, path with the slug as `{space}`, the WebDAV headers (never
  `Authorization`), an XML body or a body's length, SFE's status and `Lock-Token`. A recording kept as a test goes to
  `tests/samples/webdav-recordings/<client>-<version>.json` and gets a test in `DavRecordedTests` (statuses replayed in
  order; tokens and ETags of now replace the recorded ones). rclone's is not replayed: it sends `MKCOL`s at once, so
  their order and statuses vary between runs.
- The recorder must pass `Host` as the client sent it: rewritten to SFE's own, every tagged `If` and `Destination`
  named another host (412, 502).
- Windows' own WebClient (`net use`, Explorer) sends Basic only over https by default (`BasicAuthLevel` 1), with a
  certificate Windows trusts: not done here, as it would change the machine's settings.

## By hand, before a release

Someone runs this list on a scratch install ([running-the-app](../../docs/environment/running-the-app.md)) against
at least two servers, and notes the date, the servers and SFE version in the release's notes. What SFE does with WebDAV:
[webdav](../../docs/features/webdav.md).

### Servers

- **Nextcloud** through the WebDAV kind (its WebDAV address: `https://<host>/remote.php/dav/files/<user>/`, an app
  password); the Nextcloud kind has its own live check: [nextcloud-check](../nextcloud-check/README.md).
- **Apache mod_dav** or a NAS (Synology's WebDAV Server package, QNAP): answers a folder asked without its `/` with a
  301, which SFE follows once.
- A server on the home network needs `Sfe:Connections:AllowPrivateAddresses=true` in the configuration and a
  certificate the SFE server trusts (`https` only).

### Sign-in

- [ ] My account › Connections › Add, WebDAV: the address, user name and password; **Continue** connects at once, the
  row shows `user on host`.
- [ ] A wrong password: "The server refused the name or password."; a folder that isn't there: "no folder at that
  address"; a file's address: "a file's, not a folder's"; an `http://` address: refused before any call.
- [ ] A private address without `AllowPrivateAddresses`: "on this computer or its network"; with it: connects.
- [ ] Change the password at the server: the next listing says the connection must be signed in to again; **Sign in
  again** with the new one.
- [ ] The server's log: no password, no `Authorization` header in any line.

### Browse and download

- [ ] Folders and files with spaces, `#`, `%`, `?`, accents and emoji in their names list and open.
- [ ] A folder of 5,000 items lists once, sorted.
- [ ] A video seeks (ranges); a photo and a PDF open; one file, several and a folder download as a zip.
- [ ] Properties: size and date as the server shows them. The sidebar's storage bar: Nextcloud's quota; nothing for
  a server that tells none.

### Writes and uploads

- [ ] New folder, rename (F2), batch rename, move and copy inside (cut / copy and paste, drag); a name taken asks.
- [ ] Delete a file and a folder: the dialog says it can't be undone; both gone at the server (Nextcloud: in its
  deleted files, as plain WebDAV deletes go there).
- [ ] Upload a 2 GB file: nothing reaches the server until the last part (`connection-spools` grows beside the setup
  code), then one `PUT`; the file is there, the spool file gone. Reload mid-upload and drop it again: it goes on.
- [ ] Nextcloud keeps the uploaded file's date (`X-OC-MTime`); other servers show the upload's time.
- [ ] Upload onto a taken name: keep both gives `name (2).ext`; replace overwrites.
- [ ] Copy and move between the library and the connection (operations panel).
- [ ] Index the connection (Run now): every sync lists every folder (WebDAV tells no changes); search finds its files.

# Nextcloud check with a real server

The suites never call a Nextcloud (`FakeWebDav.Nextcloud()`). This runs the live tests against one in Docker. What
SFE does with Nextcloud: [nextcloud](../../docs/features/nextcloud.md).

```sh
bash agents/tools/nextcloud-check/run.sh          # Git Bash; Docker Desktop started first
bash agents/tools/nextcloud-check/run.sh --keep   # leaves it up (then: docker compose -f … down -v)
```

- Builds `nextcloud:31-apache` with Apache's ssl site on the WebDAV check's self-signed certificate
  (`%TEMP%/sfe-webdav-certs`, made once with openssl), on `https://localhost:8443/`; SQLite, set up at the first
  start by the image (admin `ann` / `pass word:1`), 512 MB of memory at most (about 210 MB used). The image is about
  1.3 GB, pulled once; the install takes about a minute (`--wait` on its health check).
- Makes an app password for `ann` (`occ user:auth-tokens:add`) and an account `bob` / `pass word:2` that shares a
  folder for viewing only, then runs `WebDavLiveTests` and `NextcloudLiveTests` (category `LiveWebDav`) with
  `SFE_TEST_WEBDAV_KIND=nextcloud` through `run.mjs`: ten tests, about two minutes. Files of a few bytes to 3 MB in a
  folder of each test, removed after (into the account's trash).
- Against another Nextcloud: `SFE_TEST_WEBDAV_ADDRESS` (the server's address), `SFE_TEST_WEBDAV_KIND=nextcloud`,
  `SFE_TEST_WEBDAV_NAME`, `SFE_TEST_WEBDAV_PASSWORD` (an app password), and for the read-only test
  `SFE_TEST_NEXTCLOUD_SHARER` / `SFE_TEST_NEXTCLOUD_SHARER_PASSWORD`; then `run.mjs dotnet -- --filter
  "FullyQualifiedName~WebDavLiveTests|FullyQualifiedName~NextcloudLiveTests"`.
- In Git Bash, `docker exec … ls /var/…` turns the path into a Windows one: `MSYS_NO_PATHCONV=1`. Nextcloud's log is
  `/var/www/html/data/nextcloud.log` in the container.
- Afterwards, free the machine: `docker image rm sfe-nextcloud-check-nextcloud nextcloud:31-apache`,
  `docker desktop stop`, `wsl --shutdown`.
- What it found the first time (2026-11-29): an address copied from the browser has a query (`?dir=/`), refused
  by WebDAV's address rule (the Nextcloud kind now drops it); Nextcloud previews text files too; parallel tests lock
  its SQLite database.

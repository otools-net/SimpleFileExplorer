# Changelog

What each version of SFE added or fixed. What an upgrade changes for an existing install (database, settings, first
scan) is in [docs/upgrading.md](docs/upgrading.md).

## Unreleased

### Added

- **Security log: a reverse proxy that doesn't say who its visitors are** is told once per start, naming the public
  address its visitors use and the lines the proxy lacks (nginx's `proxy_set_header`, Apache's
  `X-Forwarded-Proto`). Behind such a proxy every visitor has the proxy's address: one limit of wrong passwords for
  everyone, and a sign-in cookie not marked secure.

### Fixed

- **Security: a reverse proxy that doesn't say it is one no longer makes every visitor "this computer".** Behind
  nginx with a bare `proxy_pass` (no `proxy_set_header` lines), a Local server answered the whole internet and the
  setup link and fast sign-in counted strangers as the server's own computer. SFE now also reads what the browser
  says about the page it comes from (`Origin`, `Referer`, `Sec-Fetch-Site`): a page of another host is not this
  computer. Programs on the computer itself (curl, an external player) work as before.

## 2.0.0-rc.1

### Breaking

- **File fingerprints, version 2.** A file's fingerprint (duplicates, moved files) is now made from its first and
  last megabyte and its size (XxHash128), no longer from its first megabyte alone (SHA-1): files that differ only at
  their end are no longer taken for duplicates. Fingerprints read `2:` and 32 hexadecimal digits
  (in `api/v1/duplicates` and Sfe.Client's `DuplicateGroup.Fingerprint`). The update clears the old ones
  (SQL Server migration; SQLite at start) and the next scan makes them again, reading up to 2 MB of each file;
  meanwhile duplicates leave those files out and missing files recorded before are recognised by name, size and
  date. See [docs/upgrading.md](docs/upgrading.md#to-20).
- **The C# client library's package is `Otools.Net.Sfe.Client`** (was `Sfe.Client`), like its namespace
  (unchanged): a project referencing `Sfe.Client` changes that reference, not its code. The release's files are
  `Otools.Net.Sfe.Client.<version>.nupkg` and `.snupkg`, its symbols with SourceLink to the source on GitHub. See
  [docs/reference/client-library.md](docs/reference/client-library.md#installing-it).

### Added

- **PostgreSQL** (15 or later) as a third database, next to SQLite and SQL Server: `Sfe:Database:Provider` =
  `Postgres` and a connection string `Host=…;Database=…;Username=…;Password=…`. SFE creates and upgrades its
  databases (schema `sfe`, one database per space), names and tags match whatever their case (Unicode, not ASCII
  only), full paths follow the file system. Backups name its databases, to save with `pg_dump`. For new installs:
  an existing one can't be moved to it. See [docs/configuration.md](docs/configuration.md#database) and the compose
  example in [docs/docker.md](docs/docker.md#with-postgresql).

### Fixed

- On phones, **Administration** at the top of an administration page (back to the list of sections) was too small a
  target for a finger: it is now 24 px high.
- **Recent files** put the file just opened below others when the server's clock had gone back since (a time
  sync): it now comes first.

## Earlier versions

- 1.x (1.33.0 to 1.87.0): [changelog/1.x.md](changelog/1.x.md)

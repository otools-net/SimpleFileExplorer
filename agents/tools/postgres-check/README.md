# PostgreSQL check

What PostgreSQL and Npgsql do with the SQL and model habits SFE needs, on real servers in Docker: the measurements
behind [postgres](../../docs/development/postgres.md); and the server tests run on PostgreSQL (`tests.sh`).

```sh
bash agents/tools/postgres-check/run.sh                    # Git Bash; Docker Desktop started first; 15 17 18
bash agents/tools/postgres-check/run.sh --dotnet 15 18     # also probe.cs (Npgsql's EF provider)
bash agents/tools/postgres-check/run.sh --dotnet --no-sql 18
bash agents/tools/postgres-check/run.sh --keep 18          # leaves its container up (name printed; then docker rm -f)
```

- One `postgres:<version>-alpine` container per version (about 430 MB each, pulled once), 1 GB of memory at most,
  on a port Docker picks; removed after unless `--keep`. A version runs in about a minute.
- Each `run.sh` run has **its own containers**, `sfe-postgres-check-<version>-<pid>-<random>` (printed with each
  version's heading; `SFE_POSTGRES_CONTAINER=<name>` picks the name, `<name>-<version>` with several versions). It
  removes only its own, also when it fails or is interrupted; a name already taken stops the run before any server
  starts. Until 2026-12-05 the name was fixed (`sfe-postgres-check-<version>`) and each run first removed it.
- `probe.sql` (through `psql` in the container): the ICU case-insensitive collation (unique, `=`, ranges, `LIKE` /
  `ILIKE`), generated columns, a million rows with timings and plans, `citext` for comparison. Errors are part of the
  output (`ON_ERROR_STOP` off): an `ERROR` line may be the answer (e.g. `LIKE` refused before 18).
- `probe.cs` (`dotnet run --file`, .NET 10; restores the package once): `DateTime` kinds, EF's SQL for `Contains`,
  `StartsWith`, `ILike` + `Collate`, the schema and collation search path.
- **`tests.sh`**: the .NET server tests on PostgreSQL. Starts `postgres:<version>-alpine` (18 by default; 2 GB,
  600 connections, `fsync` off: a scratch server), sets `SFE_TEST_POSTGRES` and runs
  `agents/tools/tests/run.mjs dotnet` with the arguments after `--`; the container is removed after unless `--keep`.

  ```sh
  bash agents/tools/postgres-check/tests.sh -- -p:SfeSkipWebClient=true                       # everything
  bash agents/tools/postgres-check/tests.sh --version 15 -- -p:SfeSkipWebClient=true --filter "FullyQualifiedName~Postgres"
  ```
- Each `tests.sh` run has **its own container**, `sfe-postgres-tests-<version>-<pid>-<random>` (printed with its
  port; `SFE_POSTGRES_CONTAINER=<name>` picks the name), so several sessions can run it at once. It removes only that
  container, also when the tests fail or the run is interrupted (Ctrl+C, also while `docker run` starts it); a name already taken stops the run rather
  than remove a server another run may be using. Until 2026-12-05 the name was fixed (`sfe-postgres-tests-18`) and
  each run first removed it: two runs at once killed each other's server.
- **On Linux (WSL)**: WSL reaches a Docker port on `localhost` when the container publishes on every interface
  (`-p 0:5432`, not `127.0.0.1:0`): start one as `tests.sh` does with that, then from PowerShell
  `$env:SFE_TEST_POSTGRES = 'Host=localhost;Port=<port>;Username=postgres;Password=sfe-tests'`,
  `$env:WSLENV = 'SFE_TEST_POSTGRES'` and `agents/tools/linux-tests/run.sh` ([its README](../linux-tests/README.md)).
  The whole suite: 2425 passed, 20 min (2026-11-30; `sfe_path` case-sensitive there).
- Afterwards: `docker desktop stop`, `wsl --shutdown`; images: `docker image rm postgres:15-alpine …`.

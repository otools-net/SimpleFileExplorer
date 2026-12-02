# Backend test gotchas

Rules and infrastructure: [testing.md](testing.md). Search expectations: [search-terms.md](../features/search-terms.md).

- Never call `SqliteConnection.ClearAllPools()` in tests: under method-level parallelism it disposes handles other
  tests are opening (`ObjectDisposedException: SQLitePCL.sqlite3`, "database is locked"). `TestLibrary` clears only its
  own pool. If SQLite contention still shows up occasionally, rerun before chasing it.
- Microsoft.Data.Sqlite's pool can hand an in-use connection to a second `Open` while it grows (leaked-connection
  reclaim races `Activate`): "database is locked" from `SqliteConnection.Open()`, or a deadlocked pool.
  `SqliteOpenGate` (added by `SfeDatabase.Configure`) serialises EF's opens; open raw pooled `SqliteConnection`s in
  parallel only for a test of it (`ParallelContextsNeverShareAPooledConnection`).
- HTTP test servers are **External** (`Sfe:Mode` in `TestLibrary.Settings`): their clients have no remote address, so
  a Local server would refuse them. Local tests remove the key ([server-modes.md](../features/server-modes.md)).
- Tests call the API at `$"{V1}/…"` (`Infrastructure/ApiPaths`, imported everywhere by `Sfe.Tests.csproj`); only
  `LegacyPathTests` calls the unversioned `/api/…` aliases ([api-versioning.md](api-versioning.md)).
- A scan's `progress.Errors` is only logged: pass a `WarningLog` (`Infrastructure/`) to `CoreServices.CreateAsync` and
  use it as the assert message to see why.
- **Waits on the machine's speed** (ffmpeg making test media, workers rendering trickplay or fingerprints) go through
  `Infrastructure/SlowWork` (`UntilAsync`, `RunFfmpegAsync`, `Limit`): past the limit the test is inconclusive, not
  failed; `SFE_TEST_TIME_FACTOR` multiplies the limits (the GitHub workflow sets 3). A wait checking SFE's own
  behaviour (a stream that must end) keeps failing, with `SlowWork.Limit` for its deadline. A test relying on Windows
  file locking is inconclusive elsewhere (it would just wait: `OldSheetHeldOpenDelaysTheNewTrickplayButDoesNotFailIt`).
- **A test server must be collected once disposed** (`TestServerMemoryTests`): kept ones took the full run's test
  host past 10 GB (2026-11-30). What kept them: timers started while the server started captured the test factory's
  `AsyncLocal` (`HostFactoryResolver+HostingListener`, set while `WebApplicationFactory` runs `Main`), which holds
  the factory, its clients and the app: SQLite's process-wide pool timers (startup now runs through `Detached.Run`
  in `Program.cs`), and ASP.NET's rate-limiting middleware, whose limiters are never disposed and whose timer runs
  for good (the tests dispose them when a server stops: `Infrastructure/RateLimiterDisposal`, by reflection, owner's
  choice). A new process-wide timer or cache holding a server fails that test: find the root with
  [memory-roots](../../tools/memory-roots/README.md).
- Memory over a run: `SFE_TEST_MEMORY_LOG=<file>` (`Infrastructure/MemoryProbe`) writes a line after each test (heap,
  working set, test servers alive), `node agents/tools/tests/memory.mjs <file>` sums it up by class.
- `SqlServerMigrationTests` are inconclusive without `SFE_TEST_SQLSERVER` (a connection string to a server, no
  database: `Server=(localdb)\MSSQLLocalDB;Integrated Security=true;TrustServerCertificate=true` on Windows); each
  test makes a scratch database `SfeMigrationTest_<guid>` and drops it ([database](database.md)).
- ffmpeg tests (`TrickplayTests`, `SimilarVideoTests`) are inconclusive without `SFE_TEST_FFMPEG`/PATH. Tiny clips
  finish in milliseconds: assert "waiting" states before starting `RunAsync`. Moving test pictures: lavfi
  `mandelbrot`, `life`.
- A stream test that checks a stream *while it runs* (`StreamingTests`) needs output bigger than the test server's
  response pipe (~64 KB): a copied 4 s clip (~50 KB) ends before the next request. Add `-vf noise=alls=60:allf=t`.
- With ffmpeg on PATH, the default `FfmpegPath` (`ffmpeg`) finds it, so scans in tests run it on the fixture's fake
  media too (assert either way).
- File-tracking tests make junctions/hard links with `cmd /c mklink /J|/H` (no admin); `TestLibrary` can't delete
  through a junction, remove it first. "Registered after" ordering needs separate scans (one scan is parallel).
- "The configured user limit (128) on the number of inotify instances has been reached" (Linux, CI) = file watchers
  leaked by test servers: a `JsonConfigurationSource` given its own provider (`ResolveFileProvider`) is not disposed
  with the configuration, `Program.cs` disposes them at `ApplicationStopped`. `ConfigurationWatcherTests` counts them
  (Linux only; WSL Ubuntu has .NET 10: `dotnet test -p:SfeSkipWebClient=true` on a copy outside `/mnt/c`).
- **Linux paths of server code** (P/Invoke into libc, Unix modes, read-only mounts): run their tests in WSL with
  `agents/tools/linux-tests/run.sh` ([README](../../tools/linux-tests/README.md)); `--readonly-mount` adds the tests
  needing a read-only mount (user namespace, no sudo).
- **A multi-line raw literal takes the source file's line breaks**: CRLF in a Windows checkout with
  `core.autocrlf=true`, LF in CI's. A text compared with code's output (`FakeSftp.Key`) ends with
  `.ReplaceLineEndings("\n")` (or what the code writes), or the test passes on one machine only.
- User's app running → locked DLLs: build/test with `--artifacts-path <scratch dir>`; there,
  `TheShippedChangelogHasTheRunningVersion` fails ([build.md](../environment/build.md)).

## PostgreSQL

- `SFE_TEST_POSTGRES` (a connection string without a database) runs the whole server suite on PostgreSQL:
  `TestLibrary` gives each library a database `sfe_test_<id>` (its spaces' `sfe_test_<id>_<slug>`), dropped
  `WITH (FORCE)` when disposed; `TestLibrary.Provider` is what the settings say. Locally:
  `bash agents/tools/postgres-check/tests.sh -- -p:SfeSkipWebClient=true [--filter …]` (Docker; 23 min for the whole
  suite on PostgreSQL 18 here, 2026-11-30); in CI the job `test-postgres`.
- A test of SQLite itself (an old `.db` file upgraded, `sqlite_master`, its pool, its file on disk) starts with
  `TestLibrary.RequireSqlite()`: inconclusive on PostgreSQL. Write new tests provider-neutral where they can be:
  `TestLibrary.AccessContext()` instead of a `SqliteConnection`, `HasSpaceDatabase(slug)` instead of a `.db` file.
- PostgreSQL keeps **microseconds**, not .NET's 100 ns ticks: a date written and read back can differ below 1 µs.
  Compare to the microsecond, or give whole seconds (as clients do), never `Assert.AreEqual` on a raw `DateTime.Now`.
- Each test server keeps a pool per database: the test server runs with `max_connections=600`.

## Gotchas met in the 2.0 work

- The memory probe (`SFE_TEST_MEMORY_LOG`) slows a full run into timeouts: measure with it, check without.
- `UnreadableFile` (`tests/Sfe.Tests/Infrastructure/`) makes a file unreadable (Windows ACL, Unix mode) for a
  test and gives it back when disposed.
- A restart is tested for real in `ConnectionUploadRouteTests.AnUploadGoesOnAfterARestart`: dispose the factory and
  make another over the same `TestLibrary` (its keys folder persists, so protected text unprotects).
- `BackgroundService` (.NET 10) runs `ExecuteAsync` apart from `StartAsync`: a test of a worker waits for its
  effect.
- A docs-screenshots run leaves many `msedge` processes behind: with them, `dotnet test` took 38 minutes and 28
  tests timed out. Stop them (`Stop-Process -Name msedge -Force`) before the suite; tests failing after ~1m40 in a
  full run pass alone (load, not bugs).
- Measuring the server without a profiler: ASP.NET's debug log with a millisecond timestamp
  (`Logging__Console__FormatterOptions__TimestampFormat`, `Microsoft.AspNetCore=Debug`) shows the gaps between
  routing, the first query and the endpoint; then temporary stopwatches (reverted) narrow them down.

# Server tests on Linux (WSL)

`run.sh` runs `tests/Sfe.Tests` on Linux from WSL (Ubuntu 24.04, which has the .NET 10 SDK): it copies the working
tree (no `.git`, `node_modules`, build outputs) to `~/sfe` and runs `dotnet test` there, since building on `/mnt/c`
is slow and its outputs would mix with Windows'. The web client is not built (`-p:SfeSkipWebClient=true`).

Required ([testing](../../docs/development/testing.md#rules),
[versioning](../../docs/development/versioning-and-changelog.md#versioning)): a new or changed .NET test runs here
(its classes) before it is committed; the whole suite runs here before a version bump or tag.

```powershell
# from Windows (PowerShell): the filter goes through WSLENV (a `|` on wsl's command line is split by the shell)
$env:SFE_TEST_FILTER = 'FullyQualifiedName~DiskWritesTests|FullyQualifiedName~ListingReadOnlyRouteTests'
$env:WSLENV = 'SFE_TEST_FILTER'
wsl -d Ubuntu-24.04 -- bash /mnt/c/workspace/SimpleFileExplorer/agents/tools/linux-tests/run.sh --mounts
```

- The repository is taken at `/mnt/c/workspace/SimpleFileExplorer`; elsewhere set `SFE_REPO` (its WSL path) and add
  it to `WSLENV` (`$env:WSLENV = 'SFE_TEST_FILTER:SFE_REPO'`).
- The client is not built in WSL: the one built on Windows (`src/Sfe.Api/wwwroot`, `npm run build`) is copied for the
  test serving it (`ApiTests.ServesTheWebClientAndOpenApi`); without it that test is inconclusive (as in CI's
  PostgreSQL job). A test must not follow a redirect into the client: it would get 404 there.
- No `SFE_TEST_FILTER`: every test (long; a long run goes in the background, [long-runs](../../docs/environment/long-runs.md)).
- `--mounts` (old name `--readonly-mount`, still taken): afterwards, the tests that need mounts, run in a user
  namespace (`unshare --user --map-root-user --mount`) where mounting needs no sudo: a folder on a read-only bind
  mount (`SFE_TEST_READONLY_FOLDER`, `DiskWritesTests.AReadOnlyMountIsTold`) and a 64 MB tmpfs mounted on a plain
  folder (`SFE_TEST_MOUNTED_FOLDER`, `DiskSpaceTests.AFileSystemMountedOnAPlainFolderIsMeasuredOnItself`). Inside it the process is root: tests needing a plain user go inconclusive, so only
  those of the mount run there.
- From Git Bash, `wsl … bash /mnt/…` is mangled (the path gets Git's prefix, `$PATH` is expanded before WSL): use
  PowerShell.
- Shut WSL down after (`wsl --shutdown`): it holds the RAM it took.
- The end-to-end suite on Linux has its own tool: [e2e-linux](../e2e-linux/README.md).
- A whole run (2026-12-01) once failed 76 tests of the provider classes, each unable to load a framework assembly
  (`System.Net.Security`, `System.Web.HttpUtility`): the environment, not the code. Those classes rerun alone
  passed. Rerun the failed classes before looking further.

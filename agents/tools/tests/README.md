# Test runs that name what failed

`run.mjs` runs a test suite and prints **only what failed**: one summary line per suite, then each failed test with
its message and its own stack frames. A passing run is one line. The runner's whole output goes to a log file in the
temp folder, whose path is printed, so the output never has to be cut with `tail` or `grep`, and a failure doesn't
need a second run to be named.

```sh
node agents/tools/tests/run.mjs                 # dotnet + web: the check before a change is done
node agents/tools/tests/run.mjs dotnet          # dotnet test (Sfe.Tests and Sfe.Client.Tests)
node agents/tools/tests/run.mjs web             # the client's unit tests (ng test, Vitest)
node agents/tools/tests/run.mjs e2e             # the end-to-end tests (Playwright)
node agents/tools/tests/run.mjs quick           # the e2e quick set: @smoke and @reported on android and iphone

# arguments after -- go to the one runner named
node agents/tools/tests/run.mjs dotnet -- -p:SfeSkipWebClient=true --filter FullyQualifiedName~DiskSpaceTests
node agents/tools/tests/run.mjs web -- --include=src/app/library/sidebar/storage-bar.component.spec.ts
node agents/tools/tests/run.mjs e2e -- specs/reported.spec.ts --project=android --project=iphone
```

What it prints:

```
dotnet: running (full output: C:\Users\…\Temp\sfe-test-runs\2026-11-27T13-48-06-780Z\dotnet\output.log)
dotnet: FAILED: 2412 passed, 1 failed, 5 skipped (311 s)

  FAILED DiskSpaceTests.ReportsTheFreeSpace
    Assert.AreEqual failed. Expected:<1>. Actual:<2>.
      at Otools.Net.Sfe.Tests.Browsing.DiskSpaceTests.ReportsTheFreeSpace() in …\Browsing\DiskSpaceTests.cs:line 19

  full output: …\dotnet\output.log
```

- The exit code is 0 only when every suite passed.
- Results come from the runners' structured reports, not their console text: TRX files (`dotnet test --logger trx`),
  Vitest's JSON reporter (`ng test --reporters=json --output-file=…`), Playwright's JSON reporter
  (`PLAYWRIGHT_JSON_OUTPUT_FILE`). The e2e config's HTML report is not written then: run `npm run e2e` for it.
- When the runner stops before any result (a build error, a crash), its error lines are printed instead: `error CS…`,
  `[ERROR] TS…` with the `file:line:col` after it, or the end of the log.
- Another session's `dotnet test` still running locks the test DLLs (`MSB3027 … locked by: "testhost"`): the run says
  so in a hint. Wait for it to end; don't kill another session's test host.
- Runs are kept in `%TEMP%/sfe-test-runs/<time>/<suite>/` (`output.log`, the TRX or JSON report): the last 10, and
  every run of the last 6 hours (several runs at once, from worktrees or agents, removed each other's folders while
  they ran: the report then failed with ENOENT on `output.log`).
  Not `%TEMP%/sfe-tests`: the backend tests' libraries live there.
- **Test slots** (`slots.mjs`): at most 2 runs of `run.mjs` go at once on the machine (worktrees, agents), any suite;
  the others print `tests: waiting for one of 2 test slots (held by: …)` and start when one is freed. A slot is a file
  in `%TEMP%/sfe-test-slots/` (the run's process id, start and arguments), removed when the run ends and taken over
  when its process is gone or it is older than 3 hours. `SFE_TEST_SLOTS=<n>` changes the count (`0`: no limit);
  `SFE_TEST_SLOTS_DIR` the folder (the tool's tests use their own).
- A message is cut after 20 lines and a stack after 6 of the test's own frames (runner frames left out): the rest is in
  the log.
- A lower-case drive letter in the client's folder (`c:\workspace\…`, which VS Code and its terminals give) makes every
  spec file of `ng test` fail with "Vitest failed to find the runner", no test run: the test bed's setup
  (`angular:test-bed-init`) gets a second copy of `vitest`, loaded through the other spelling. `run.mjs` puts the
  drive letter in capitals; by hand, `cd C:\…` (Git Bash: `cd /c/…` is fine) before `npm test`. Found 2026-11-27.
- A `--reporters=json` without `--output-file` writes `src/Sfe.Web/.vitest/` (not ignored by git): delete it.
- **e2e in worktrees**: each git worktree runs the app on its own port and work folder (from a hash of its path,
  `tests/e2e/scripts/instance.mjs`; the main checkout keeps 5181 and `<tmp>/sfe-e2e`), so `run.mjs e2e` in two
  worktrees at once no longer shares a server, a build or a report. `SFE_E2E_PORT` and `SFE_E2E_WORK` still win.
  Before 2026-12-07 they shared both, and `SFE_E2E_SKIP_BUILD=1` reused the other worktree's build.
- Files: `run.mjs` (arguments, running, the run folder), `dotnet.mjs`, `web.mjs`, `e2e.mjs` (one per runner: command
  and reading its report; `quickSet`, the quick set's arguments), `report.mjs` (what is printed).
- `e2e -- --grep "@smoke|@reported"` without `--project` is **not** the quick set: the `@reported @timing` tests pick
  `android-slow`, whose `dependencies` (every other device) then run in full, `--grep` or not (475 tests, 16 min,
  2026-11-30). Use `quick`. The `|` itself reaches Playwright intact (no shell between).
- `memory.mjs <log>` sums up a dotnet run's memory log (`SFE_TEST_MEMORY_LOG=<file>`, written by
  `tests/Sfe.Tests/Infrastructure/MemoryProbe.cs`: heap, working set and test servers alive after each test): the
  peak, the servers left, the classes after which the heap grew most. Tests run in parallel: a trend, not a bill.
  The probe collects fully after each test: the whole run took 103 min instead of ~35 here, and 33 tests timed out
  ("The client aborted the request"), passing without it (2026-11-30). Measure with it; check without.
- The tool's own tests: `node --test agents/tools/tests/*.test.mjs` (`e2e-instance.test.mjs`: the worktree defaults; `quick-set.test.mjs`: `quickSet` is the `e2e:quick`
  script of `tests/e2e/package.json`, and lists only tagged tests on the two phones).
- `--filter "Name=A|Name=B"` re-runs failed tests by name, but misses a data-row test (`[DataRow]`, its name
  carries the row's values): re-run those by class, `--filter "FullyQualifiedName~SearchCombinationTests"`.

# Testing: rules and infrastructure

Code: `tests/Sfe.Tests/` (`Infrastructure/`: `TestLibrary`, `CoreServices`, `ApiClients`, `WarningLog`); client
`src/Sfe.Web/src/testing/` (`setup.ts`, `fakes.ts`) and `*.spec.ts` next to the code. Gotchas:
[testing-backend.md](testing-backend.md), [testing-client.md](testing-client.md). End-to-end (the real app in
phone-sized browsers): `tests/e2e/`, [testing-e2e.md](testing-e2e.md).

## Rules

- **Every new feature comes with tests**, in the same change: backend (MSTest in `tests/Sfe.Tests`) for server
  behaviour, frontend (a `*.spec.ts`) for client behaviour, both when it spans the two.
- A bug fix gets a test that fails without it.
- Not done until `dotnet test` and `npm test` pass. Agents run them with `node agents/tools/tests/run.mjs` (both;
  `dotnet`, `web` or `e2e` for one, runner arguments after `--`): it prints only the failed tests with their messages,
  the whole output in a log file ([README](../../tools/tests/README.md)).
- **A new or changed .NET test also runs on Linux in WSL** before it is committed (owner's rule, 2026-11-30): CI runs
  on Linux, where `\` and `:` are file-name characters, names are case-sensitive and Windows-only APIs are missing,
  so a test passing here can fail there (1.87.0: two tests typed `\` as a separator). Run its classes with
  [linux-tests](../../tools/linux-tests/README.md) (`SFE_TEST_FILTER`), then `wsl --shutdown`. A test that is right
  on one system only says so (`Assert.Inconclusive` on the other), never a path that means another thing there.
- A change seen on phones (layout, touch, menus, dialogs, viewers) also runs the quick set (`node
  agents/tools/tests/run.mjs quick`, or `npm run e2e:quick` in `tests/e2e`) and the specs of its area; a phone bug
  fix adds an end-to-end test that fails without it ([testing-e2e.md](testing-e2e.md)). The
  whole suite runs before `edge` is merged into `main`.
- **No file over 8 GB** in any test or load tool run (owner's rule, 2026-11-24): this machine hasn't the resources.
  Heavier runs (100+ GB) wait until there are: an open point in [release-2.0-plan](release-2.0-plan.md).

## Backend

- Each test gets its own `TestLibrary` (temp tree with odd/Unicode names + own SQLite file, setup code, keys folder;
  with `SFE_TEST_POSTGRES`, its own PostgreSQL database instead: [testing-backend](testing-backend.md#postgresql)).
- `CoreServices.CreateAsync` for Core (no accounts: the server level only).
- `WebApplicationFactory<Program>` for HTTP through `ApiClients` (`CreateFactory`, `SetUpAsync` = signed in as the
  server administrator, `SignInAsync`, `Create` = a visitor; all send `X-SFE-Request`). The test server has no network
  address: `CreateFrom(factory, "203.0.113.7")` (header `ApiClients.AddressHeader`, applied by a startup filter before
  the app's middleware) for limits per address and forwarded headers (`127.0.0.1` = a local proxy).
- A test that makes a database first (`CoreServices`, an old settings file + index) and then starts the HTTP server
  meets the update gate: call `ApiClients.MigrateAsync(factory)` before anything else.
- Core has `InternalsVisibleTo Sfe.Tests`.
- Media a test needs (videos, audio, pictures made by ffmpeg) come from `tests/samples/media` through `TestSamples`,
  never rendered by the test ([test-samples.md](test-samples.md)).
- New search cases go in `SearchCombinationTests` (data rows over its fixture).

## Client

- A `*.spec.ts` next to the code; components get `mockApi()` + `testProviders(api)` + `loadConfig(api)` from
  `src/testing/fakes.ts` (`fakeConfig()` = a server administrator with every right; `limitedConfig(rights)` = another
  account; `settingsValues()` = a valid value for every settings field).
- `Api` itself is tested with `HttpTestingController`.
- The administration page: `adminPageProviders(api)` + `RouterTestingHarness` (navigate to `/` and back for a new page
  and form).

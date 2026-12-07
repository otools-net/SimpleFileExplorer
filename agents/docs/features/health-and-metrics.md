# Health checks and metrics (F8)

Code: Api `Monitoring/` (`HealthEndpoints`, `ReadinessCheck`, `HealthProbe`), `Program.cs` (`--health` first, then
`AddSfeHealth`, `MapHealthEndpoints`), `Dockerfile` (`HEALTHCHECK`). Tests: `tests/Sfe.Tests/Monitoring/`
(`HealthRouteTests`, `HealthProbeTests`), `AnonymousRouteTests`. User docs: `docs/administration/monitoring.md`,
`docs/docker.md#health-check`.

## Health (F8.1, 2026-12-07)

- `GET`/`HEAD` `/health/live` (no check) and `/health/ready` (`ReadinessCheck`): ASP.NET Core's health checks (shared
  framework, no package), outside `/api`: `RequestGuard` never sees them, so they answer before the setup, during an
  update and in Local mode from other computers. Not in the OpenAPI document (`MapHealthChecks` endpoints carry no
  API description). `AllowAnonymous`, listed in `AnonymousRouteTests`.
- `/health` alone stays the client's Library health page (`app.routes.ts`): only the two sub-paths are routes.
- Body: the status word only (`Healthy`, `Degraded`, `Unhealthy`), `Cache-Control: no-store` (the middleware's
  default): no version, path or database name to strangers.
- Ready: `MigrationStatus.Unavailable` or the accounts database not answering `CanConnectAsync` within 3 s =
  Unhealthy (503). An update waiting (`IsBlocking`: Required, Running, Failed, Newer) = **Degraded, still 200**: a
  failing readiness would take the only pod out of the Service, and the administrator could no longer reach the
  update page. The answer is kept 5 s (`ReadinessCheck.Life`, one check at a time) so strangers can't make it hit the
  database per request. Only the accounts database is checked, not each space's index.
- `--health [address]` (`HealthProbe`, before anything else in `Program.cs`): GET `<address>/health/ready`, prints
  `SFE at <url>: 200 Healthy`, exit 0 on 2xx, 1 otherwise, 2 for an address that isn't http(s). Default address: the
  first `http://` entry (else the first) of `Urls` / `ASPNETCORE_URLS` / `DOTNET_URLS` from the environment
  (case-insensitive), else `http://localhost:5080`; host `+`, `*`, `0.0.0.0`, `[::]` → `localhost`. A loopback https
  address skips the certificate check (its own server). It doesn't read `appsettings.json` nor the command line of the
  running server: a port set with `--urls` needs the address after `--health`.
- Docker: `HEALTHCHECK --interval=30s --timeout=10s --start-period=60s --retries=3 CMD ["/app/Sfe.Api",
  "--health"]`. `runtime-deps` has neither curl nor wget, and adding one would grow the image; the self-contained
  binary starts in well under a second for this. `--start-interval` left out (older engines refuse unknown flags).

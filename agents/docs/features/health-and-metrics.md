# Health checks and metrics (F8)

Code: Api `Monitoring/` (`HealthEndpoints`, `ReadinessCheck`, `HealthProbe`; `MetricsEndpoints`, `MetricsReport`,
`SpaceMetrics`, `RequestMetrics`, `RequestCounts`, `MeterTotals`, `PrometheusText`; `MonitoringSetup`), `Program.cs`
(`--health` first, then `AddSfeMonitoring`, `UseSfeMonitoring` first middleware, `MapSfeMonitoring`), `Dockerfile`;
Core `Diagnostics/SfeMeter`, `Options/Server/MetricsOptions` (`SfeOptions.Metrics`), `ScanProgress`,
`ConnectionCacheStore.KnownBytes`, `TenantRegistry.Started`; `SecurityServiceCollectionExtensions.SchemeOf`. Tests:
`tests/Sfe.Tests/Monitoring/` (`HealthRouteTests`, `HealthProbeTests`, `MetricsRouteTests`, `PrometheusTextTests`),
`AnonymousRouteTests`; `agents/tools/security-check/` ("Health and metrics"). User docs:
`docs/administration/monitoring.md`, `docs/docker.md#health-check`, `docs/configuration.md#metrics`.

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

## Metrics (F8.2, 2026-12-07)

- **Own exporter, no package.** `OpenTelemetry.Exporter.Prometheus.AspNetCore` is still prerelease (1.21.0-beta.1 on
  2026-12-07) and brings the OpenTelemetry SDK; SFE needs about twenty series. `PrometheusText` writes the text format
  0.0.4 (HELP/TYPE once per metric, label values escaped `\` `"` newline, invariant numbers, `+Inf`);
  `PrometheusText.Format` = `text/plain; version=0.0.4; charset=utf-8` (not `…Type`: `ProblemTypesTests` takes every
  string constant named `…Type`, and every `type:` in src/Sfe.Api even in a comment, for a problem type). Scan totals
  go through `System.Diagnostics.Metrics` (`SfeMeter`, meter `Sfe`: `dotnet-counters` sees them too), summed by
  `MeterTotals` (a `MeterListener`, created at start by `MetricsEndpoints.Prepare`, else scans before the first scrape
  were lost). The meter is static: in the test process every server's totals hold all servers' scans (assert `>=`).
- `GET /metrics` (`MapGet`, `AllowAnonymous`, `ExcludeFromDescription`: not in the OpenAPI document), outside `/api`.
  `MetricsOptions` bound by `AddSfeMetrics` (`IOptionsMonitor<SfeOptions>` is per library and throws at the root):
  read at each request. Off: 404. Token set (≥ 16): `Authorization: Bearer` compared in fixed time (SHA-256 of both),
  else 401 + `WWW-Authenticate: Bearer` (from this computer too); never `?access_token=`. No token:
  `LocalVisitor.IsOnThisComputer` (loopback, no forwarding header, loopback `Host`, no other page's `Origin`), else
  404. Token too short: 404 for all and a warning at start. Not a web setting: only the configuration.
- `SchemeOf` sends a `/metrics` bearer to the cookie scheme, not `AccessTokenAuthentication`: a scraper's wrong token
  would otherwise count as wrong access tokens and make its address wait (`WrongMetricsTokensAreNotWrongAccessTokens`).
- `RequestMetrics` is the first middleware (refusals and errors count), always on (an `Interlocked` add per request).
  Keys bounded: area `api` / `dav` / `monitoring` / `web`, the usual and WebDAV methods (others `OTHER`), status code.
  No route label (static assets are one endpoint per file).
- Per space (`SpaceMetrics`, label `space` = tenant id, `sfe_space_info` gives the name), only started spaces
  (`TenantRegistry.Started`, never starts one): scan running, folders waiting, thumbnails rendering / waiting,
  trickplay rendering / waiting, connection syncs. A space stopped meanwhile (`ObjectDisposedException`) is skipped.
- **Nothing proportional to the libraries per scrape**: memory only. Thumbnail and trickplay cache sizes are not
  given (a walk of millions of files); the connections' cache only once something counted it
  (`ConnectionCacheStore.KnownBytes`, never measured for the page). Webhook outbox length left out (a database query).
- Also: `sfe_build_info{version}` (fine behind the page's gate), `sfe_spaces_started`, `sfe_log_entries_waiting`
  (`AuditLogProvider.Queued`), `process_cpu_seconds_total`, `process_resident_memory_bytes`,
  `process_start_time_seconds`, `dotnet_gc_heap_bytes`.
- security-check runs with the page on and no token: through the proxy on SFE's computer 404, a made-up token 404,
  `localhost:8080` from that computer 200, the container `healthy`.

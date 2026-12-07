# Health checks and metrics

SFE can tell other programs whether it is working. Docker, Kubernetes, a load balancer or a monitoring tool can ask
SFE at two addresses, and nobody needs to sign in for this. SFE can also give
[Prometheus](https://prometheus.io/) numbers about its work, such as the requests that it answered and the work that
waits in each space. These addresses are not part of the [API](../reference/api.md).

## Health checks

| Address | What it says |
|---|---|
| `/health/live` | SFE is running and answers requests. It checks nothing else. |
| `/health/ready` | SFE can take visitors: it can read its accounts database. |

Each address answers with one word:

- **Healthy** (status 200): all is well.
- **Degraded** (status 200): SFE waits for its update, or its databases belong to a later version of SFE. Only the
  update page works until someone confirms the update with the setup code ([Upgrading](../upgrading.md)). The answer
  is still 200, so that a proxy or a load balancer keeps sending visitors to SFE, and you can open the update page.
- **Unhealthy** (status 503): SFE can't read its database. For example, the PostgreSQL server is stopped or doesn't
  answer within 3 seconds. The server's [log](logs.md) says what went wrong.

The answers never say which version of SFE runs, where its files are or which database it uses, because anyone can
ask. SFE checks its database at most once every 5 seconds, however often it is asked.

`/health` without a second part is the [Library health](../user-guide/library-health.md) page, not a health check.

### In Docker

SFE's image has a health check: every 30 seconds, Docker runs `/app/Sfe.Api --health` in the container. This asks
`/health/ready`, and `docker ps` then shows the container as **healthy** or **unhealthy**. After 3 failed checks in a
row, the container is unhealthy. Docker doesn't restart an unhealthy container by itself, but a compose file can wait
for SFE to be healthy before it starts another service:

```yaml
services:
  proxy:
    depends_on:
      sfe:
        condition: service_healthy
```

The check asks the address of the `Urls` variable (`http://+:8080` in the image). If you change the port with `--urls`
on the command line instead, give the check that address too:

```yaml
    healthcheck:
      test: ['CMD', '/app/Sfe.Api', '--health', 'http://localhost:9000']
```

### In Kubernetes

```yaml
livenessProbe:
  httpGet: { path: /health/live, port: 8080 }
  periodSeconds: 30
readinessProbe:
  httpGet: { path: /health/ready, port: 8080 }
  periodSeconds: 10
startupProbe:
  httpGet: { path: /health/live, port: 8080 }
  failureThreshold: 30
  periodSeconds: 5
```

If SFE runs under a virtual directory (for example `/sfe/`), put it in front of each address: `/sfe/health/ready`.

### Anywhere else

`Sfe.Api --health` works with every package of SFE. It asks the SFE that runs on the same computer whether it is
ready, prints the answer, and stops. Its exit code is 0 when SFE is ready, and 1 when SFE is not ready or doesn't
answer. Without an address, it takes the first address of the `Urls`, `ASPNETCORE_URLS` or `DOTNET_URLS` environment
variable, or `http://localhost:5080`. You can also give the address yourself: `Sfe.Api --health http://localhost:8080`.

## Metrics for Prometheus

The metrics page, `/metrics`, is off until you turn it on. It is in Prometheus' text format, so Prometheus and the
tools that read the same format (Grafana Agent, VictoriaMetrics, Telegraf) can collect it.

### Turning it on

Turn it on in the [configuration](../configuration.md#metrics), not on the administration page:

| Setting | What it does |
|---|---|
| `Sfe:Metrics:Enabled` | `true` turns the page on. When it is off, `/metrics` answers as a page that doesn't exist (404). |
| `Sfe:Metrics:Token` | A secret of at least 16 characters. When you set one, anyone who sends it may read the page, from any computer. |

Without a token, only a program on SFE's own computer may read the page, at `http://localhost:<port>/metrics`. A
request that comes through a reverse proxy, even one on the same computer, doesn't count as SFE's own computer, so the
page stays closed to the internet. This is enough when Prometheus runs on the same computer as SFE, but not when SFE
runs in Docker and Prometheus runs in another container: give SFE a token then.

With a token, Prometheus sends it in the `Authorization: Bearer` header. Without the right token, the page answers
401. A token shorter than 16 characters keeps the page closed for everyone, and the server's log says so at start.
Make the token long and random, for example with `openssl rand -hex 24`.

In Docker:

```sh
docker run -d --name sfe -p 8080:8080 \
  -e Sfe__Metrics__Enabled=true \
  -e Sfe__Metrics__Token=<your long random secret> \
  -v sfe-data:/data -v /srv/media:/library \
  ghcr.io/otools-net/sfe:latest
```

The page tells which version of SFE runs, the names of the spaces, and how much the server is used. Keep the token as
secret as a password, and don't make the page reachable from the internet through your reverse proxy.

### Prometheus' configuration

```yaml
scrape_configs:
  - job_name: sfe
    scrape_interval: 30s
    metrics_path: /metrics
    authorization:
      type: Bearer
      credentials_file: /etc/prometheus/sfe-token   # the token, alone in the file
    static_configs:
      - targets: ['sfe:8080']
```

Without a token (Prometheus on SFE's own computer), leave out `authorization` and use `localhost:5080` (or SFE's port)
as the target.

### What the page holds

| Metric | What it counts |
|---|---|
| `sfe_build_info{version}` | The version of SFE that runs (always 1). |
| `sfe_http_requests_total{area,method,code}` | The requests that SFE answered since it started. `area` is `api` (the app and programs), `dav` (the [network drive](../user-guide/network-drive.md)), `monitoring` (these pages) or `web` (the app's pages and files). |
| `sfe_http_request_duration_seconds_sum` and `_count` `{area}` | The time that SFE took to answer, in all. Divide the two to get the average time. |
| `sfe_scan_files_indexed_total` | The files that scans wrote to an index, in every space. `rate()` of it gives the speed of scanning. |
| `sfe_scan_folders_scanned_total` | The folders that scans went through, in every space. |
| `sfe_space_info{space,name}` | Each space that runs, with its number and its name (always 1). The other metrics name a space by its number. |
| `sfe_scan_running{space}` | 1 while a scan of the space runs. |
| `sfe_scan_folders_waiting{space}` | The folders that the running scan found and hasn't scanned yet. |
| `sfe_thumbnails_rendering{space}` and `sfe_thumbnails_waiting{space}` | The [thumbnails](thumbnails.md) being made, and those waiting for their turn. |
| `sfe_trickplay_videos_rendering{space}` and `sfe_trickplay_videos_waiting{space}` | The videos whose [trickplay](trickplay.md) frames are being made, and those waiting. |
| `sfe_connection_syncs_running{space}` | The [connections](connections.md) whose index is being synced. |
| `sfe_spaces_started` | The spaces that run. |
| `sfe_log_entries_waiting` | The [log](logs.md) entries waiting to be written to the database. |
| `sfe_connection_cache_bytes` and `sfe_connection_cache_limit_bytes` | What the cache of the connections' files holds, and the most that it may hold. The first one shows only after SFE needed to count the cache. |
| `process_cpu_seconds_total`, `process_resident_memory_bytes`, `process_start_time_seconds`, `dotnet_gc_heap_bytes` | The processor time and the memory that SFE uses, and when it started. |

The page reads only what SFE already keeps in memory, so a scrape costs almost nothing, however big the libraries
are. For the same reason, the page doesn't give the size of the thumbnail and trickplay caches: SFE would have to read
every file of the cache. To follow these sizes, watch the disk or the volume that holds the cache folder, for example
with Prometheus' node exporter.

# Health checks and metrics

SFE can tell other programs whether it is working. Docker, Kubernetes, a load balancer or a monitoring tool can ask
SFE at two addresses, and nobody needs to sign in for this. These addresses are not part of the
[API](../reference/api.md).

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

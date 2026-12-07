# Docker

SFE's image runs it as an **External** server ([modes](administration/system.md#installation)): other people open it
from their devices; the library folder and ffmpeg come from the container's environment, never from the web page.
ffmpeg is in the image. It is published at `ghcr.io/otools-net/sfe` for `linux/amd64` and `linux/arm64` (a PC or
server, a NAS, a Raspberry Pi 4/5).

The image is built on Ubuntu 26.04 LTS, and its ffmpeg is Ubuntu's ffmpeg package, version 8.0. Ubuntu's ffmpeg is
licensed under the GNU GPL, version 2 or later. SFE itself is licensed under the MIT licence: it runs ffmpeg as a
separate program and contains none of ffmpeg's code.

## Run it

```sh
docker run -d --name sfe -p 8080:8080 \
  -v sfe-data:/data \
  -v /srv/media:/library \
  ghcr.io/otools-net/sfe:latest
docker logs sfe        # the setup code, the first time
```

Then open `http://<the host>:8080`, enter the setup code, and create the administrator ([First start](first-start.md)).

The repository's `docker-compose.yml` does the same with `docker compose up -d`; its comments show the optional
settings below.

The repository's [docker/](../docker/README.md) folder has a compose example for each of these setups: PostgreSQL,
https behind Caddy, https behind Traefik, a reverse proxy on the host, several libraries, and e-mail.

### Behind a reverse proxy

`-p 8080:8080` publishes SFE's plain-http port on every address of the host, and Docker's published ports pass by
the host's firewall (ufw included): on a host with a public address, anyone reaches SFE without https, beside the
proxy. With a reverse proxy on the host, publish the port on the host's loopback only, and trust Docker's networks
(seen from inside the container, the host's proxy comes from there):

```sh
docker run -d --name sfe -p 127.0.0.1:8080:8080 \
  -e Sfe__Security__TrustedProxies__0=172.16.0.0/12 \
  -e Sfe__Security__RequireHttps=true \
  -v sfe-data:/data -v /srv/media:/library \
  ghcr.io/otools-net/sfe:latest
```

The compose file has the same lines, commented. A proxy in another container of the same compose file needs no
published port at all: the [caddy](../docker/caddy/docker-compose.yml) and
[traefik](../docker/traefik/docker-compose.yml) examples show this. [Putting SFE on the internet](administration/internet.md) has the proxies' blocks and the rest
of the checklist.

### Health check

The image has a health check: `docker ps` shows the container as **healthy** once SFE answers, and **unhealthy** when
SFE can't read its database. A compose file can start another service only once SFE is healthy
(`condition: service_healthy`). [Health checks and metrics](administration/monitoring.md#in-docker) says more.

### Image tags

| Tag | What |
|---|---|
| `latest` | The last release |
| `1.80.0` | That release: pin it to update only when you choose |
| `1.80` | The last fix of 1.80 |
| `edge` | The work not released yet (each change to the main branch): to try, not for your library |

The last release (`latest` and its two tags) is built again every week from the same source, with the newest
packages of Ubuntu. `docker compose pull` then brings the security fixes that Ubuntu has published since, for the
system and for ffmpeg, without changing SFE. Older versions' tags stay as they were.

### Building it yourself

From a checkout of the repository: `docker build -t sfe .`, then `sfe` instead of `ghcr.io/otools-net/sfe:latest`
in the commands (`build: .` in the compose file). For another platform: `docker buildx build --platform linux/arm64 …`.

## Folders

| In the container | What | Notes |
|---|---|---|
| `/data` | Settings, keys, setup code; also the databases, caches and logs unless they go elsewhere (below) | A volume: keep it, or every restart is a new install. SFE's own folder (its content root): `appsettings.json` is made there on the first start, the index is `data/sfe.db` |
| `/library` | The first space's library (`Sfe__Root`) | Mount it read-only (`:ro`) for browsing only; read-write to rename, move, upload, edit and delete from SFE |

### Where the database, the caches and the logs go

Each can have its own folder, given by an environment variable; mount a volume or a host folder there:

| Variable | What goes there | Default |
|---|---|---|
| `SFE_DATA` | Settings, keys, setup code (SFE's content root) | `/data` |
| `SFE_DATABASE_DIR` | The SQLite databases: `sfe.db`, and `tenants/` for the other spaces | `/data/data` |
| `SFE_CACHE_DIR` | Thumbnails, trickplay, video fingerprints, the other spaces' caches | `/data/data/thumbs` |
| `SFE_LOGS_DIR` | The daily log files | `/data/data/logs` |

```sh
docker run -d --name sfe -p 8080:8080 \
  -v sfe-data:/data \
  -v sfe-database:/database -e SFE_DATABASE_DIR=/database \
  -v /mnt/fast-disk/sfe-cache:/cache -e SFE_CACHE_DIR=/cache \
  -v /srv/media:/library \
  sfe
```

- The image has `/database`, `/cache` and `/logs` ready (owned by SFE's user), so a named volume mounted there starts
  writable. Any other path works too if SFE's user can write it; the container stops at once, saying which folder, when
  it can't.
- SFE's own settings win over these variables when given: `ConnectionStrings__Sfe` (e.g. SQL Server or PostgreSQL,
  with `Sfe__Database__Provider=SqlServer` or `Postgres`: [below](#with-postgresql)), `Sfe__Thumbnails__CacheDirectory`, `Sfe__Logs__Directory`.
- **Moving them later:** stop the container and move the files first. A new `SFE_DATABASE_DIR` without `sfe.db` in it
  starts an empty install (accounts, tags and index gone from view, though the old file stays where it was). A new
  `SFE_CACHE_DIR` only costs time: thumbnails and trickplay are made again.

SFE runs as the image's `app` user (uid 1654): it must be able to read the library (and write it, for file
management). On a host folder owned by someone else, give that user access, or run the container as the folder's owner
(`--user 1000:1000`, then make `/data` and the other folders writable for that user too).

## Settings

The image sets:

| Variable | Value |
|---|---|
| `Sfe__Mode` | `External` |
| `Urls` | `http://+:8080` |
| `Sfe__Root` | `/library` |
| `Sfe__Thumbnails__FfmpegPath` | `/usr/bin/ffmpeg` |

Any setting can be given the same way (`-e Sfe__…`, or `environment:` in a compose file; `__` stands for `:` of
[Configuration](configuration.md)), or edited in `/data/appsettings.json` (then restart the container). A variable
always wins over the file. The usual ones:

- `Sfe__Setup__Code`: a setup code of your own (at least 12 characters) instead of the one SFE prints in its log.
- `Sfe__Tenants__UseAllowedRoots=true` with `Sfe__Tenants__AllowedRoots__0`, `__1`…: the folders other
  [spaces](administration/spaces-and-accounts.md) may use; mount them (e.g. `-v /srv/family:/libraries/family`) and
  allow their parent (`/libraries`). By default only folders inside the library.
- `Sfe__Security__TrustedProxies__0`: a reverse proxy on another address than the container's own (e.g. the Docker
  network `172.16.0.0/12`), so that sign-in limits see the visitors' addresses
  ([Putting SFE on the internet](administration/internet.md#in-docker)); with https,
  `Sfe__Security__RequireHttps=true`.
- `ConnectionStrings__Sfe` and `Sfe__Database__Provider=SqlServer` or `Postgres`: SQL Server or PostgreSQL instead of
  the built-in SQLite database ([below](#with-postgresql)).
- `TZ`: the time zone of schedules and logs (default UTC).

To change the library folder later, change the `/library` mount (or `Sfe__Root`) and restart: the page can't, the
server being External.

### With PostgreSQL

A compose file with a PostgreSQL service next to SFE (15 or later; [Database](configuration.md#database)):

```yaml
services:
  sfe:
    image: ghcr.io/otools-net/sfe:latest
    ports: ['8080:8080']
    volumes:
      - sfe-data:/data
      - /srv/media:/library
    environment:
      Sfe__Database__Provider: Postgres
      ConnectionStrings__Sfe: Host=db;Database=sfe;Username=sfe;Password=change-me
    depends_on:
      db:
        condition: service_healthy
  db:
    image: postgres:18-alpine
    environment:
      POSTGRES_USER: sfe
      POSTGRES_PASSWORD: change-me
    volumes:
      - sfe-db:/var/lib/postgresql
    healthcheck:
      test: ['CMD', 'pg_isready', '-U', 'sfe']
      interval: 5s
      retries: 12
volumes:
  sfe-data:
  sfe-db:
```

SFE creates its databases (`sfe`, then `sfe_<short name>` for each further space) on the first start. Back them up
with `pg_dump` (`docker compose exec db pg_dump -U sfe -Fc sfe > sfe.dump`, and each space's database):
SFE's own backup holds the settings, not PostgreSQL's data ([Backup](administration/system.md#backup)). Images
`postgres` 18 and later keep their data under `/var/lib/postgresql` (earlier ones: `/var/lib/postgresql/data`).

## Updating

```sh
docker pull ghcr.io/otools-net/sfe:latest
docker rm -f sfe && docker run … (as above)
```

With the compose file: `docker compose pull && docker compose up -d`. A built image: `git pull`, `docker build -t sfe .`,
then the same. The data volume keeps everything; the first page after an update asks for the setup code to confirm it
([Upgrading](upgrading.md)), and [CHANGELOG.md](../CHANGELOG.md) says what changed.

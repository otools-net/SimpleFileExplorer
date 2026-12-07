# Docker image

Files: `Dockerfile`, `build/docker/entrypoint.sh`, `.dockerignore`, `docker-compose.yml` (example); user doc
[docs/docker.md](../../../docs/docker.md). Modes: [server-modes.md](../features/server-modes.md).

- Compose examples per setup: `docker/<setup>/docker-compose.yml`, listed in `docker/README.md` (a user text) and in
  the root README. A new example gets a folder, a line in both, and is checked by
  [compose-examples-check](../../tools/compose-examples-check/README.md) (`--live` starts postgres, caddy, traefik).
- An `environment:` key with only commented lines under it is refused by Compose ("must be a mapping"): keep one real
  entry (the root file's `TZ`).
- `docs/` is copied into the server stage (the help is built into `Sfe.Api.dll`: [help](../features/help.md)).
- Three stages: `node:24-bookworm-slim` runs `npm ci` + `npm run build` (writes `src/Sfe.Api/wwwroot`); the SDK stage
  restores with only the project files first (layer cache), then publishes the **portable** build
  (`-p:SfePortable=true -p:SfeSkipWebClient=true`, RID from `TARGETARCH`: `amd64` → `linux-x64`, `arm64` →
  `linux-arm64`); `runtime-deps:10.0-resolute` (Ubuntu 26.04, has ICU) + `apt-get install ffmpeg`, user `$APP_UID`
  (1654). Why that base: "Base system" below.
- Both build stages run on `$BUILDPLATFORM`: an arm64 image only emulates the last stage's `apt-get`.
- Portable build = web root next to the exe, content root `--contentRoot /data` (as `build/linux/AppRun`). The
  configuration is read from the content root: the entry point copies the shipped `appsettings.json` to `/data` on
  the first start (without it the defaults would pick SQL Server). Data paths stay relative: the index is
  `/data/data/sfe.db`.
- Environment: `Sfe__Mode=External`, `Urls=http://+:8080`, `ASPNETCORE_HTTP_PORTS=` (empty: else "Overriding
  HTTP_PORTS" at each start), `Sfe__Root=/library`, `Sfe__Thumbnails__FfmpegPath=/usr/bin/ffmpeg`,
  `Sfe__OpenBrowser=false`. `HostingKind.Docker` comes from the base image's `DOTNET_RUNNING_IN_CONTAINER`.
- The entry point is `/bin/sh` (dash): an environment variable with a dot in its name (`Logging__LogLevel__Microsoft.
  AspNetCore…`) never reaches SFE. Pass such a setting on the command line (`command:` in compose,
  `--Logging:LogLevel:…=…`); checked 2026-12-01 by `agents/tools/proxy-check/`.
- **Data folders by variable** (the entry point, not the app): `SFE_DATA` (content root), `SFE_DATABASE_DIR` →
  `ConnectionStrings__Sfe=Data Source=<dir>/sfe.db` (other spaces' databases go beside it, `tenants/`), `SFE_CACHE_DIR`
  → `Sfe__Thumbnails__CacheDirectory` (thumbnails, trickplay, fingerprints, spaces' caches, server work folder),
  `SFE_LOGS_DIR` → `Sfe__Logs__Directory`. Each only when SFE's own variable isn't set. The script checks each folder is
  writable and exits naming it. `/data`, `/database`, `/cache`, `/logs` exist in the image owned by `$APP_UID`: a named
  volume mounted on a path the image lacks is root's (not writable).
- The console box offers no code-free setup there (`LocalVisitor.ExternalByConfiguration`, also used by
  `Program.NewInstallAsync`).
- Never built by `build/build.sh` / `build.ps1` (decided 2026-10-19); published by GitHub Actions
  (`.github/workflows/docker-image.yml`: tests, then `ghcr.io/otools-net/sfe` for both platforms; tags `vX.Y.Z` →
  version, `X.Y`, `latest`; `main` → `edge`; the `edge` branch → nothing; a manual run may add a tag of its own):
  `.github/workflows/docker-image.yml`. Every Monday `.github/workflows/image-rebuild.yml` rebuilds the newest
  release tag without pre-release (no cache, base pulled) and republishes its version, `X.Y` and `latest` (owner's
  decision, 2026-12-01). `.github/workflows/dependencies.yml` (Mondays and each push to `edge`) fails on a
  vulnerable NuGet package (`dotnet list … --vulnerable --include-transitive`) or npm package of the client
  (`npm audit --omit=dev`).
- `SFE_COMMIT` (build argument) → `-p:SourceRevisionId`: the commit shown next to the version, as `.git` isn't in the
  build context.
- Docker Desktop not running gives "failed to connect … docker_engine": start it and wait for `docker version` to
  show a server; when done, `docker desktop stop` then `wsl --shutdown` (both hold RAM). Where it is installed here:
  `agents/local-machine-rules.md`.
- Smoke test (2026-10-19, 1.79.0): `docker build -t sfe:test .`, run with a volume on `/data` and a folder on
  `/library` (`-p 18080:8080`), code from `docker logs`, `POST api/setup` with it from the host, `api/browse` 200,
  `api/config` `mode: external`, `features.thumbnails: true` (ffmpeg found). With `SFE_DATABASE_DIR=/database` and
  `SFE_CACHE_DIR=/cache` on named volumes: `sfe.db` in `/database`, thumbnails of a PNG and a WebM (made in the
  container with `ffmpeg -f lavfi -i testsrc`) in `/cache`, nothing under `/data/data` but keys and the setup code;
  `SFE_CACHE_DIR=/usr/x` exits 1 naming the folder. arm64: built with `docker buildx build --platform linux/arm64
  --load` (emulated), the binary starts.

## Base system (H1, 2026-12-07)

- `runtime-deps:10.0-resolute` (Ubuntu 26.04 LTS, both platforms) since H1; before, `10.0` = `10.0-noble` (Ubuntu
  24.04, ffmpeg 6.1.1, "Copyright 2000-2023": the exposure check's `old-ffmpeg` notice, no HEIF reader). The
  build stages stay on `sdk:10.0` and `node:24-bookworm-slim`: the self-contained build only needs a glibc as old.
- .NET 10 `runtime-deps` tags on 2026-12-07 (MCR's tag list): `noble`, `resolute`, `alpine3.22`–`3.24`,
  `azurelinux3.0`/`4.0` (+ distroless); **no Debian** (`trixie-slim` only for the previews). Their ffmpeg:

  | Base | ffmpeg | Repository | Licence of the build |
  |---|---|---|---|
  | `noble` (Ubuntu 24.04) | 6.1.1-3ubuntu5 | universe; never updated in the public archive since 2024 | GPL-2.0+ |
  | `resolute` (Ubuntu 26.04) | 8.0.1-3ubuntu2 | universe; no update yet | GPL-2.0+ |
  | `alpine3.24` | 8.1.4 | community (kept until the next Alpine release, ~6 months) | GPL-3.0+ (`--enable-version3`) |
  | `azurelinux3.0`, `4.0` | none | | |

- **Why Ubuntu 26.04:** the same family as before (glibc, apt, ICU, user 1654, same environment variables): no change
  of RID, entry point or behaviour for existing installs; LTS until 2031 for the system's own packages (OpenSSL,
  glibc, ICU are in main and patched). ffmpeg 8.0 is two major versions newer. **Not solved:** Ubuntu's ffmpeg is in
  universe, whose security fixes are not promised (noble's never got one in the public archive): the weekly rebuild
  brings the system's fixes, not ffmpeg's. The notice comes back in 2027 (source year 2025 ≤ year − 2) unless Ubuntu
  updates it.
- **Alpine, not chosen:** newer ffmpeg (8.1) updated within its branch, but musl means another RID
  (`linux-musl-x64`/`arm64`) for the published binary, no ICU in `runtime-deps:…-alpine` (the `-extra` tags have it),
  busybox, and a base bump every six months as community support ends. A candidate if ffmpeg updates matter more
  than staying on glibc.
- **ffmpeg's licence:** Ubuntu builds it with `--enable-gpl` (libx264, libx265), without `--enable-nonfree` or
  `version3`, in both 24.04 and 26.04: GPL-2.0-or-later, unchanged by H1. SFE (MIT) only runs it as a separate
  program; the image ships it as the distribution's package, as before. Said in `docs/docker.md`.
- **HEIF in ffmpeg 8.0.1:** a single picture (`still.heic`) decodes directly; a grid shows as a "Tile Grid" stream
  group, but the command line takes only its first tile (64×48 of the 120×90 sample) and ignores `irot`. SFE's own
  tile path ([heic-and-raw](../features/heic-and-raw.md)) stays; `TheGridLooksAsFfmpegsOwnHeifReaderShowsIt` is
  inconclusive there (Windows' 2026 git build reads grids).
- **Size:** 1.08 GB → 1.22 GB unpacked, 338 → 379 MB compressed (amd64, `docker image inspect` `.Size`): ffmpeg 8's
  libraries (613 MB of packages installed instead of 532). arm64 (`docker buildx build --platform linux/arm64
  --load`, emulated, about 4 minutes): ffmpeg 8.0.1 too, 360 MB compressed, `--health` answers 200 Healthy.
- **Checks of the move:** [image-ffmpeg-tests](../../tools/image-ffmpeg-tests/README.md) (the ffmpeg tests on the
  image's Ubuntu and ffmpeg), [image-upgrade-check](../../tools/image-upgrade-check/README.md) (an install made with
  the old image started with the new one), proxy-check and security-check with `SFE_CHECK_IMAGE`.
- **Subtitles on Ubuntu's ffmpeg (6.1 and 8.0 alike, not H1):** `tracks-4s-chapters.mkv` starts at −0.023 s (AAC
  priming); Ubuntu's ffmpeg shifts the WebVTT cues by +23 ms (`00:00.523`), Windows' 2026 build doesn't, so
  `VideoSubtitleTests.ATextTrackComesAsWebVttAndIsKeptUntilTheVideoChanges` failed there. Right as it is: the same
  ffmpeg's streams shift the frames alike ([video-tracks](../features/video-tracks.md)); the test takes 0.500–0.549.

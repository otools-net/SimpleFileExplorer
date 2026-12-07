# Upgrade check: an install of one image started with another

An SFE install made with one Docker image, then started with another on the same volumes, as a user does with
`docker compose pull && docker compose up -d`. Made for H1 (the image's base system moved from Ubuntu 24.04 to 26.04,
[docker](../../docs/environment/docker.md#base-system-h1-2026-12-07)); works for any two images.

```sh
# Git Bash; Docker Desktop started first; both images exist
SFE_UPGRADE_FROM=ghcr.io/otools-net/sfe:latest SFE_UPGRADE_TO=sfe:wt-x bash agents/tools/image-upgrade-check/run.sh
SFE_UPGRADE_FROM=sfe:old SFE_UPGRADE_TO=sfe:new bash agents/tools/image-upgrade-check/run.sh --keep  # keeps volumes
```

- The library is a temporary folder with committed samples (two JPEGs, `still.heic`, `grid-rotated.heic`,
  `preview.dng`, an MP4), mounted read-only on `/library`. Three named volumes: `/data`, `/database`
  (`SFE_DATABASE_DIR`), `/cache` (`SFE_CACHE_DIR`), named after `SFE_UPGRADE_NAME` (default `sfe-upgrade-check`), and
  the port `SFE_UPGRADE_PORT` (default 18091) on 127.0.0.1.
- With the first image: setup (fixed code, account `owner`), a scan, a search, the five thumbnails, the exposure check.
  With the second one: the update page confirmed with the setup code when the version differs, then PASS/FAIL lines:
  the session cookie of before still valid, sign-in, the same search, every thumbnail 200, the thumbnails of before
  kept (same time and size: not made again), the folders' owners, no `old-ffmpeg` notice, ffmpeg found, the
  container's health check `healthy`. Exit 1 when one failed.
- curl is a Windows program in Git Bash: its cookie file needs a Windows path (`cygpath -m`), since
  `MSYS_NO_PATHCONV` (for docker's paths) stops the conversion.
- Light: one SFE container; about 2 minutes, most of it waiting for the health check (every 30 s).
- First run (2026-12-07): from the image built before H1 and from the published `latest` (2.0.0) to the Ubuntu
  26.04 image: everything passed.

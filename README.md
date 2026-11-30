# Simple File Explorer (SFE)

[![Build](https://github.com/otools-net/SimpleFileExplorer/actions/workflows/docker-image.yml/badge.svg)](https://github.com/otools-net/SimpleFileExplorer/actions/workflows/docker-image.yml)
[![Version](https://img.shields.io/github/v/tag/otools-net/SimpleFileExplorer?sort=semver&label=version)](CHANGELOG.md)
[![Licence: MIT](https://img.shields.io/github/license/otools-net/SimpleFileExplorer?label=licence)](LICENSE)

**Your media library and cloud storage in one private web app: browse, view, search, tag and manage millions of
files from any browser, on your own server.**

SFE shows the folders you already have (a local disk, a network share) and your Dropbox, Google Drive, WebDAV,
Nextcloud, SFTP and FTP storage; views photos, videos, audio, documents and archives; indexes everything for search
and tags; finds duplicates and similar videos; and keeps folders in sync. It runs on Windows, Linux, macOS or Docker,
for one person or a family, with accounts, rights and several libraries ("spaces").

![SFE showing a folder of photos](docs/images/library-grid.png)

## Highlights

- **Free and open source** (MIT): no account to create, no subscription, no limits on files or users.
- **Your folders stay as they are**: no import, no copies, no hidden storage format. Other programs keep working on
  the same files, and uninstalling SFE leaves them untouched.
- **Up in a few minutes**: a Docker image (PCs, NASes, Raspberry Pi 4/5) or a portable download, then a setup page in
  the browser. SQLite is built in; SQL Server or PostgreSQL if you prefer.
- **Private and fully local**: nothing is sent anywhere, and no part of the page comes from the internet.
- **Cloud and file servers as folders**: Dropbox, Google Drive, WebDAV, Nextcloud, SFTP and FTP / FTPS browsed,
  previewed, searched and tagged like the library; files copied or moved between them; **sync jobs** that keep two
  folders the same, on a schedule, with a dry run first.
- **Views almost anything**: pictures, videos (converted by ffmpeg while they play when the browser can't read them),
  audio, text and code, Markdown, JSON, CSV, subtitles, PDF, EPUB, Flash, and archives explored without unpacking.
- **Search and tags**: a small query language (size, type, resolution, duration, tags, paths), explained as you type;
  tags on files, folders or whole search results.
- **Manage files safely**: resumable uploads, move, copy, rename many at once, compress, extract, edit text and
  pictures; deletes go to a trash, saved files keep their previous version, Ctrl+Z undoes, and nothing is ever left
  half copied.
- **For the whole family**: accounts and groups, guests where you allow them, rights down to a single folder, a home
  folder and a dashboard for each person.
- **On every device**: the same app on a desktop, a tablet or a phone, in the browser; no app to install.
- **Fast on big libraries, light on the server**: millions of files and huge archives open at once, in around 150 MB
  of memory.
- **An API for your programs**: everything the web client does is a documented JSON API (OpenAPI), called with
  personal access tokens, and a C# client library.

| | |
|---|---|
| ![The dashboard](docs/images/dashboard.png) | ![A video in the viewer](docs/images/video-viewer.png) |
| ![A Dropbox folder in SFE](docs/images/connection-listing.png) | ![The library on a phone](docs/images/phone-library.png) |

## Quick start

### Docker

```sh
docker run -d --name sfe -p 8080:8080 \
  -v sfe-data:/data \
  -v /srv/media:/library \
  ghcr.io/otools-net/sfe:latest
docker logs sfe        # the setup code, the first time
```

Open `http://<the host>:8080`, enter the setup code, and create the administrator. `/srv/media` is your library
(add `:ro` to only browse it); ffmpeg is in the image. The repository's [docker-compose.yml](docker-compose.yml) does
the same with `docker compose up -d`; with PostgreSQL: [Docker](docs/docker.md#with-postgresql).

### Portable package

1. Get `SFE-<version>-win-x64.zip` (Windows) or `SFE-<version>-x86_64.AppImage` (Linux), made by `build/build.ps1`
   or `build/build.sh` ([Installation](docs/installation.md#portable-packages)), or run from source with the .NET 10
   SDK and Node.js: `dotnet run --project src/Sfe.Api`.
2. Start it: `SFE\Sfe.Api.exe` on Windows (it opens your browser), the AppImage on Linux.
3. Open `http://localhost:5080`. On the computer SFE runs on, no code is asked; from another device, enter the
   **setup code** shown in SFE's window (also kept in `data/setup-code.txt`).
4. Choose how SFE is used (**Local**: on this computer, for its administrators; **External**: opened by others), pick
   the folder of your library, then create the administrator.

Then ⋮ menu › **Scan this folder** to index the library. Optional: [ffmpeg](https://ffmpeg.org/) (on the `PATH`, or
picked on the setup page) for video thumbnails, trickplay, similar videos, durations and playing any video.

## Supported formats

| Kind | Formats | How |
|---|---|---|
| Pictures | JPEG, PNG, GIF (animated too), WebP, AVIF, BMP, TIFF | Viewer with zoom, thumbnails, crop in the browser |
| Videos | MP4, WebM, MKV, MOV, AVI, M4V, WMV, MPEG, TS, FLV, 3GP | The app's player, trickplay; converted by ffmpeg while playing when the browser can't read them; external players (VLC…) |
| Audio | MP3, FLAC, M4A, AAC, OGG, Opus, WAV | Player in the viewer |
| Text and code | Plain text, logs, configuration, over 100 programming languages highlighted | Read, find, follow a growing log, edit and save (encodings and line endings kept) |
| Documents | Markdown, JSON, CSV / TSV, SRT / VTT subtitles, PDF, EPUB | Rendered (Markdown), a tree (JSON), a table (CSV), cues played in their video (subtitles), pages (PDF, EPUB) |
| Flash | SWF | Played by Ruffle, bundled |
| Archives | ZIP (Zip64, AES and ZipCrypto passwords; Deflate, Deflate64, BZip2, LZMA, Zstandard, XZ, PPMd), 7Z, RAR 4 and 5, TAR, TAR.GZ / .BZ2 / .XZ | Explored without unpacking (millions of entries), their files opened in place; extracted; zips made with Compress (AES-256 passwords) |
| Containers | CBZ / CBR, EPUB, DOCX / XLSX / PPTX, ODT, JAR, APK, NUPKG… | **Open as archive**: the files they are made of |

## Principles

- **Fully local and private**: no CDN, web fonts, telemetry or external call; every library the client uses is
  bundled. Nothing leaves your network except what you send to your own connections.
- **Built for big libraries**: no request costs in proportion to a folder or the index (paged, keyset queries,
  streamed downloads).
- **Content is untrusted**: library files are served sandboxed and never run as pages of the app; hostile archive
  names and links are left out, and zip bombs refused.
- **Every action has a right**, checked on the server, per space and per folder; the client only hides what the
  server would refuse.
- **Upgrades keep installs working**: each change to the database, settings or stored files ships with its tested
  migration, on SQLite, SQL Server and PostgreSQL alike.

## Documentation

The documentation is also inside SFE: **Help** in the ⋮ menu (searchable, and the same version as the server).

| | |
|---|---|
| [Installation](docs/installation.md) | Portable packages, from source, IIS, Windows service, systemd |
| [Docker](docs/docker.md) | The container image, volumes, compose with PostgreSQL |
| [First start](docs/first-start.md) | The setup code, the first administrator, a lost password |
| [Configuration](docs/configuration.md) | `appsettings.json`, environment variables, the database |
| [Upgrading](docs/upgrading.md) | What each version changes on an existing install ([2.0](docs/upgrading.md#to-20)) |
| [User guide](docs/README.md#using-sfe) | Dashboard, browsing, viewer, text files, archives, player, editors, managing files, search, tags |
| [Administration](docs/administration/README.md) | Every page of the administration, connections, sync jobs |
| [Reference](docs/README.md#reference) | Rights, settings levels, search syntax, API, C# client library |
| [Changelog](CHANGELOG.md) | What each version added, changed or fixed |

All documentation: [docs/](docs/README.md). Building, testing and the code: [AGENTS.md](AGENTS.md).

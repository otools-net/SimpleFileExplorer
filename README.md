# Simple File Explorer (SFE)

[![Build](https://github.com/otools-net/SimpleFileExplorer/actions/workflows/docker-image.yml/badge.svg)](https://github.com/otools-net/SimpleFileExplorer/actions/workflows/docker-image.yml)
[![Version](https://img.shields.io/github/v/tag/otools-net/SimpleFileExplorer?sort=semver&label=version)](CHANGELOG.md)
[![Licence: MIT](https://img.shields.io/github/license/otools-net/SimpleFileExplorer?label=licence)](LICENSE)

**Your media library and cloud storage in one private web app: browse, view, search, tag and manage millions of
files from any browser, on your own server.**

SFE shows the folders that you already have, on a local disk or a network share, and your Dropbox, Google Drive,
WebDAV, Nextcloud, SFTP and FTP storage. It opens photos, videos, audio, documents and archives in its viewer. It
indexes every file so that you can search and tag them, it finds duplicates and similar videos, and it keeps folders
in sync. SFE runs on Windows, Linux, macOS or Docker, for one person or for a whole family, with accounts, rights and
several libraries ("spaces").

![SFE showing a folder of photos](docs/images/library-grid.png)

## Highlights

- **Free and open source** (MIT): you don't create an account or pay a subscription, and there is no limit on the
  number of files or users.
- **Your folders stay as they are**: SFE doesn't import or copy your files, and it doesn't keep them in a hidden
  format. Other programs keep working on the same files, and if you uninstall SFE, your files stay as they were.
- **Up in a few minutes**: start the Docker image (on PCs, NASes, Raspberry Pi 4/5) or a portable download, then
  finish the setup on a page in the browser. SQLite is built in, and you can use SQL Server or PostgreSQL if you
  prefer.
- **Private and fully local**: SFE sends nothing anywhere, and no part of the page comes from the internet.
- **Cloud and file servers as folders**: you can browse, preview, search and tag your Dropbox, Google Drive, WebDAV,
  Nextcloud, SFTP and FTP / FTPS storage like the library. You can also copy or move files between them. **Sync
  jobs** keep two folders the same on a schedule. You can try a sync job first with a dry run, which changes nothing.
- **Views almost anything**: SFE opens pictures, videos, audio, text and code, Markdown, JSON, CSV, subtitles, PDF,
  EPUB and Flash, and you can explore an archive without unpacking it. When the browser can't read a video, ffmpeg
  converts it while it plays.
- **Search and tags**: a small query language lets you search by size, type, resolution, duration, tag or path, and
  SFE explains your search as you type. You can tag files, folders or all the results of a search.
- **Manage files safely**: uploads continue where they stopped. You can move, copy, compress and extract files, rename
  many files at once, and edit text files and pictures. Deleted items go to a trash, a file that you save over keeps
  its previous version, and Ctrl+Z undoes your latest action. SFE never leaves a file half copied.
- **For the whole family**: each person has an account, a home folder and a dashboard. Groups give rights, which can
  go down to a single folder, and visitors can use a space without an account if you allow it.
- **Accounts that are hard to break into**: you can add a second step at sign-in, with a code from an authenticator
  app. SFE refuses weak passwords. **My account** lists the browsers that are signed in to your account, and you can
  sign them out from there, or end the share links that you gave.
- **A forgotten password without a trip to the server**: when the server can send e-mail, you can reset your
  password with a code that SFE mails to you. An administrator can also send you a reset e-mail, or give you a reset
  code.
- **Ready for the internet**: the administration overview checks how SFE is exposed to the internet, and it names
  the setting that fixes each problem that it finds. A page of the help explains how to put SFE behind a reverse
  proxy (nginx, Caddy, Traefik, Apache, IIS) and how to require https.
- **On every device**: SFE is the same app on a desktop, a tablet or a phone. It runs in the browser, so there is no
  app to install.
- **Fast on big libraries, light on the server**: libraries of millions of files and huge archives open without
  waiting, and the server uses around 150 MB of memory.
- **An API for your programs**: everything that the web client does is also in a documented JSON API (OpenAPI). Your
  programs call it with personal access tokens, and a C# client library is available.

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

Open `http://<the host>:8080`, enter the setup code, and create the administrator. `/srv/media` is your library. If
SFE should only browse it, add `:ro` after `/library`. ffmpeg is in the image. The repository's
[docker-compose.yml](docker-compose.yml) does the same with `docker compose up -d`.

The [docker/](docker/README.md) folder has a compose example for each of these setups:

| Example | What it sets up |
|---|---|
| [postgres](docker/postgres/docker-compose.yml) | SFE with PostgreSQL as its database |
| [caddy](docker/caddy/docker-compose.yml) | SFE on the internet over https, behind Caddy |
| [traefik](docker/traefik/docker-compose.yml) | SFE on the internet over https, behind Traefik |
| [host-proxy](docker/host-proxy/docker-compose.yml) | SFE behind a reverse proxy that is installed on the server itself |
| [several-libraries](docker/several-libraries/docker-compose.yml) | Several libraries, with the database, the caches and the logs on their own volumes |
| [mail](docker/mail/docker-compose.yml) | SFE that sends e-mail, so that people can reset a forgotten password |

### Portable package

1. Download `SFE-<version>-win-x64.zip` (Windows) or `SFE-<version>-x86_64.AppImage` (Linux) from the latest release
   on the [Releases page](https://github.com/otools-net/SimpleFileExplorer/releases). The release also has
   `SHA256SUMS.txt`, so that you can check the downloaded files. You can also make the packages yourself with
   `build/build.ps1` or `build/build.sh` ([Installation](docs/installation.md#portable-packages)), or run SFE from
   source with the .NET 10 SDK and Node.js: `dotnet run --project src/Sfe.Api`.
2. Start SFE. On Windows, run `SFE\Sfe.Api.exe`, which opens your browser. On Linux, run the AppImage.
3. Open `http://localhost:5080`. On the computer that SFE runs on, SFE doesn't ask for a code. On another device,
   enter the **setup code**, which SFE's window shows. SFE also keeps it in `data/setup-code.txt`.
4. Choose how SFE is used. **Local** means that it is used on this computer, by its administrators. **External**
   means that other people open it. Then pick the folder of your library and create the administrator.

Then open the ⋮ menu and choose **Scan this folder** to index the library. [ffmpeg](https://ffmpeg.org/) is optional.
SFE uses ffmpeg when it finds it on the `PATH`, or when you pick it on the setup page. With ffmpeg, SFE makes video
thumbnails and trickplay, finds similar videos, reads durations and plays any video.

## Supported formats

| Kind | Formats | How |
|---|---|---|
| Pictures | JPEG, PNG, GIF (animated too), WebP, AVIF, BMP, TIFF | Shown in the viewer, with zoom and thumbnails. You can crop them in the browser. |
| Videos | MP4, WebM, MKV, MOV, AVI, M4V, WMV, MPEG, TS, FLV, 3GP | Played in the app's player, with trickplay. When the browser can't read a video, ffmpeg converts it while it plays. You can also open videos in an external player (VLC…). |
| Audio | MP3, FLAC, M4A, AAC, OGG, Opus, WAV | Played in the viewer. |
| Text and code | Plain text, logs, configuration, over 100 programming languages highlighted | You can read a file, find text in it, follow a log while it grows, and edit and save it. SFE keeps its encoding and line endings. |
| Documents | Markdown, JSON, CSV / TSV, SRT / VTT subtitles, PDF, EPUB | Markdown is rendered, JSON is shown as a tree and CSV as a table. Subtitles are played in their video. PDF and EPUB are shown as pages. |
| Flash | SWF | Played by Ruffle, which is bundled with SFE. |
| Archives | ZIP (Zip64, AES and ZipCrypto passwords; Deflate, Deflate64, BZip2, LZMA, Zstandard, XZ, PPMd), 7Z, RAR 4 and 5, TAR, TAR.GZ / .BZ2 / .XZ | Explored without unpacking, even with millions of entries, and their files open in place. You can extract them. **Compress** makes zips, with AES-256 passwords if you want. |
| Containers | CBZ / CBR, EPUB, DOCX / XLSX / PPTX, ODT, JAR, APK, NUPKG… | **Open as archive** shows the files that they are made of. |

## Principles

- **Fully local and private**: SFE uses no CDN, web fonts, telemetry or external call, and every library that the
  client uses is bundled. Nothing leaves your network except what you send to your own connections.
- **Built for big libraries**: the cost of a request doesn't grow with the size of a folder or of the index. Queries
  are paged with keysets, and downloads are streamed.
- **Content is untrusted**: SFE serves library files in a sandbox and never runs them as pages of the app. It leaves
  out hostile names and links in archives, and it refuses zip bombs.
- **Every action has a right**: the server checks the right, per space and per folder. The client only hides what
  the server would refuse.
- **Sign-ins are guarded**: the server keeps every session, so signing out ends the session on the server too. SFE
  slows down repeated wrong passwords, and it can require a second step at sign-in for administrators or for
  everyone.
- **Upgrades keep installs working**: each change to the database, settings or stored files ships with its tested
  migration, on SQLite, SQL Server and PostgreSQL alike.

## Documentation

The documentation is also inside SFE: open **Help** in the ⋮ menu. You can search it there, and it is the same
version as the server.

| | |
|---|---|
| [Installation](docs/installation.md) | Portable packages, from source, IIS, Windows service, systemd |
| [Docker](docs/docker.md) | The container image, volumes, compose with PostgreSQL |
| [First start](docs/first-start.md) | The setup code, the first administrator, a lost password |
| [Configuration](docs/configuration.md) | `appsettings.json`, environment variables, the database |
| [Upgrading](docs/upgrading.md) | What each version changes on an existing install ([2.0](docs/upgrading.md#to-20)) |
| [User guide](docs/README.md#using-sfe) | Dashboard, browsing, viewer, text files, archives, player, editors, managing files, search, tags |
| [Administration](docs/administration/README.md) | Every page of the administration, connections, sync jobs |
| [Putting SFE on the internet](docs/administration/internet.md) | The checklist, a reverse proxy, a CDN, fail2ban, the firewall |
| [My account](docs/administration/my-account.md) | Password, sessions, e-mail, second step at sign-in, share links, access tokens |
| [Reference](docs/README.md#reference) | Rights, settings levels, search syntax, API, C# client library |
| [Changelog](CHANGELOG.md) | What each version added, changed or fixed |

All the documentation is in [docs/](docs/README.md). [AGENTS.md](AGENTS.md) says how to build and test SFE, and
how its code is organised.

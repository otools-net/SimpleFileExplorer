# SFE documentation

Everything about installing, using and administering **SFE — Simple File Explorer**. The short overview is the
[project README](../README.md); building, testing and the code are in [AGENTS.md](../AGENTS.md).

![The library in the grid layout](images/library-grid.png)

## Getting started

| Page | What it covers |
|---|---|
| [Installation](installation.md) | Running from source, portable packages, IIS, Windows service, systemd |
| [Docker](docker.md) | The container image: volumes, environment, updating |
| [First start](first-start.md) | The setup code, creating the first administrator, fast sign-in, recovering a lost password |
| [Configuration](configuration.md) | `appsettings.json`, environment variables, every server setting, the database |
| [Upgrading](upgrading.md) | What each version changes on an existing install |

## Using SFE

| Page | What it covers |
|---|---|
| [Signing in](user-guide/signing-in.md) | The sign-in page, visitors, switching spaces, the ⋮ menu |
| [Browsing](user-guide/browsing.md) | Folders, layouts, sorting, quick links, folder pictures, resolutions and durations, copying paths, themes, phones |
| [Viewer](user-guide/viewer.md) | Opening pictures, videos, audio, text files and office documents full screen |
| [Picture formats](user-guide/picture-formats.md) | The pictures SFE shows, HEIC photos and camera RAW files (CR2, CR3, NEF, ARW, DNG, RAF), and pairs and bursts shown as one tile |
| [Archives](user-guide/archives.md) | Exploring zip, 7z, rar and tar archives without unpacking them: their folders, files and sizes, files opened from inside them |
| [Text files](user-guide/text-files.md) | Reading text files, Markdown, JSON (a tree), CSV (a table), subtitles, PDF and EPUB books: highlighting, find, go to line, reading settings (fonts, size, width, colours), a page of their own, Open as text |
| [Editing text files](user-guide/editing-text.md) | Changing and saving text files, who may save over them, copies, changes made elsewhere, previous versions |
| [Video player](user-guide/video-player.md) | The player's controls and keys, its own window, external players |
| [Picture editor](user-guide/picture-editor.md) | Cropping a picture, saving it over the original or as a new file |
| [Managing files](user-guide/managing-files.md) | New folders, renaming and deleting, the trash, the item menu |
| [Search](user-guide/search.md) | The search box, the query language, explanations, history |
| [Library health](user-guide/library-health.md) | Temporary and empty files, media that can't be read, wrong extensions and names, the biggest files |
| [Sharing](user-guide/sharing.md) | What a person without an account sees when they open a share link: the password, the shared files, the viewer and downloads |
| [Activity](user-guide/activity.md) | What was added, moved, copied, renamed, deleted and tagged in the space or in a folder, grouped, and who did it; the Recently added card; how long it is kept |
| [Descriptions](user-guide/descriptions.md) | A description in Markdown for each file, shared by the space: writing it in the details panel or the properties, reading it under the viewer, finding files by it |
| [Collections](user-guide/collections.md) | Albums of files from anywhere in the library, in an order of your own: making them, adding files, changing the order, the cover, sharing them with the space |
| [Tags](user-guide/tags.md) | Tagging files, selections, folders and searches; the tag sidebar |
| [Scanning](user-guide/scanning.md) | Keeping the index current, removing folders from it |
| [Phones and the installed app](user-guide/phones.md) | Installing SFE as an app, adding it to an iPhone's home screen, what the app keeps on the device, sharing files to SFE from Android |
| [Network drive](user-guide/network-drive.md) | Opening a space from Windows Explorer, macOS Finder, Linux, rclone and apps such as Infuse, VLC, nPlayer and KOReader (WebDAV): turning it on, the token as the password, the address, Windows' limits, locks |
| [Backing up a phone](user-guide/phone-backup.md) | Copying a phone's camera to SFE with PhotoSync or FolderSync, through the network drive, and what to expect |
| [Keyboard and command palette](user-guide/keyboard.md) | Every key of SFE, the list of keys (**?**) and the command palette (Ctrl+K) |
| [Help](user-guide/help.md) | These pages inside SFE: the contents, searching them, the **?** of the administration pages |

## Administration

| Page | What it covers |
|---|---|
| [The administration page](administration/README.md) | Layout, settings levels, saving, locks |
| [Wizards](administration/wizards.md) | Administration jobs step by step: opening a wizard, moving through it, the new-space wizard |
| [Interface](administration/interface.md) | Theme, listings, search box |
| [Playback](administration/playback.md) | Video player, external player, data server |
| [Scanning](administration/scanning.md) | What scans skip, file types, what scans read |
| [File management](administration/file-management.md) | The trash, deleting, which names are accepted, the network drive's settings, the work folder |
| [Keep alive](administration/keep-alive.md) | Keeping a library folder on a network share from being dropped |
| [Tags](administration/tags.md) | The tag list and editor, the sidebar's history |
| [Duplicates & moves](administration/duplicates-and-moves.md) | Duplicates, similar videos, moved files |
| [Thumbnails](administration/thumbnails.md) | Previews in listings and the viewer |
| [Trickplay](administration/trickplay.md) | Frames along each video, hover previews |
| [Picture editor](administration/picture-editor.md) | Where edited pictures go, their quality |
| [Spaces & accounts](administration/spaces-and-accounts.md) | Spaces (libraries), groups, accounts, visitors |
| [Connections](administration/connections.md) | Dropbox, Google Drive, WebDAV, Nextcloud, SFTP and FTP: setting them up, adding one, browsing, searching and tagging their files, copies with the library |
| [Background tasks](administration/background-tasks.md) | Tasks, schedules, history and logs, sync jobs, [webhooks](administration/webhooks.md) |
| [Logs](administration/logs.md) | The server's messages, warnings and errors, searched by text, date and severity |
| [System](administration/system.md) | Version, API reference, installation, backups |
| [Putting SFE on the internet](administration/internet.md) | The checklist, a reverse proxy (nginx, Caddy, Traefik, Apache, IIS, Docker) and the network drive behind it, a CDN, fail2ban, the firewall |
| [Health checks and metrics](administration/monitoring.md) | `/health/live` and `/health/ready` for Docker, Kubernetes and load balancers, the image's health check, the metrics page for Prometheus |
| [My account](administration/my-account.md) | Personal preferences, password |

## Reference

| Page | What it covers |
|---|---|
| [Rights](reference/rights.md) | Every right, who gets it by default |
| [Settings by level](reference/settings-levels.md) | Environment, server, space and user values; locks |
| [Search syntax](reference/search-syntax.md) | Every search term, with the fine print |
| [API](reference/api.md) | The JSON API: its address (`/api/v1`), what stays compatible, the old addresses, error types, its documentation |
| [C# client library](reference/client-library.md) | The `Otools.Net.Sfe.Client` package for .NET programs: installing it, the token, examples (files, uploads, jobs, search, tags), errors, versions |
| [Changes from the .NET Framework version](reference/changes-from-netfx.md) | What the port changed |

## Words used in these pages

- **Library**: a folder of the server whose files SFE shows, with its **index** (the database of its files, used by
  search, tags and duplicates).
- **Space**: one library with its own groups, accounts, tags and settings. A server can hold several; the first one
  is created at the first start.
- **Server administrator**: an account with every right in every space, plus the server's own settings.

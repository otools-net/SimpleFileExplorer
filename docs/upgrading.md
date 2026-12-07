# Upgrading

Install the new version over the old one (or replace the portable package, keeping its `appsettings.json` and `data`
folder). The index, tags, thumbnails, trickplay and settings are kept: new database tables and columns are added by
the update described below, on SQL Server, PostgreSQL and SQLite alike. The notes after it say what you may notice.

## The update page (1.37 and later)

When the new version starts on an install of an earlier version, it changes nothing yet: every page shows the **update
page** and the app can't be used, by anyone, until the update is done.

![The update page](images/update-page.png)

1. The page says which version the databases belong to and lists every change since then (from the
   [changelog](../CHANGELOG.md)).
2. It asks for the **setup code**, the same as for the [first start](first-start.md#the-setup-code). If the server has
   none any more, the page says where to set it for the way your server runs; set it and restart.
3. **Download a backup** (recommended) saves a zip file of the databases and configuration files, to go back to the
   earlier version if needed (see [Backups](administration/system.md#backup)).
4. **Start the update** updates the databases (accounts, then every space's index), the settings and the caches when
   the version changes their layout, and follows it on the page. **Open SFE** then opens the library; sessions of before keep working.

If the update stops on an error, the page shows it: fix the cause (the server's log has the details) and start it
again. What the update did and why it stopped are shown to the person who typed the setup code; anyone else opening
the page only reads that the reason is in the server's log. Before you confirm, nothing in the databases or the settings file has been changed, so you can still go back
to the earlier version by installing it again.

- Installs from before 1.37 recorded no version: the page says "an earlier version" and lists every change.
- A database that belongs to a **later** version than the one installed is never touched: install that version again,
  or restore a backup made with this one.
- While the database can't be reached at all (e.g. SQL Server starts after SFE), the page says so and SFE keeps trying.
- With `Sfe:Database:MigrateOnStartup` set to `false`, you update the schema yourself and SFE doesn't check versions.

## To 2.1

- **The Docker image is built on Ubuntu 26.04 LTS** instead of Ubuntu 24.04, and its ffmpeg is version 8.0 instead
  of 6.1. You have nothing to do: pull the new image and start it as before. The container keeps its volumes, so the
  settings, the index, the thumbnails and the sessions are kept, and SFE runs as the same user. Because ffmpeg is
  newer, the [exposure check](administration/README.md#exposure-check) no longer reports an old ffmpeg. If you build
  your own image on top of SFE's image, check the Ubuntu packages that you add: some of them have other names or
  versions in Ubuntu 26.04.

- **Storage limits get a table and a column** (`StorageQuotas`, and `DefaultQuotaMegabytes` in `Tenants`, added by
  the update's migration; on SQLite at start). No account has a limit until an administrator sets one. After the
  update, SFE counts what each account's home folder holds from the index, one folder at a time, in the background.
  See [Storage limits](administration/spaces-and-accounts.md#storage-limits).
- **Music tags.** The update's migration adds nine empty columns to the `Files` table of each space's database
  (`TrackTitle`, `Artist`, `AlbumArtist`, `Album`, `TrackNumber`, `DiscNumber`, `ReleaseYear`, `Genre` and
  `MusicTagsVersion`), with two indexes. On SQLite, SFE adds them at start. About three minutes after each space
  starts, the **Read music tags** background task reads the tags of the audio files that are already indexed. It
  reads only the tags at the start and at the end of each file. Until it ends, `artist:` and the other music terms
  don't find every song.
- **Webhooks get two tables** (`Webhooks` and `WebhookDeliveries`, added by the update's migration; on SQLite at
  start). They stay empty until someone makes a webhook. The Administrators group of each space gets the new right
  `webhooks.manage` once; the other groups don't. See [Webhooks](administration/webhooks.md).
- **Single sign-on gets a table** (`ExternalLogins`, added by the update's migration; on SQLite at start). It stays
  empty, and single sign-on stays off, until an administrator turns it on under System › Single sign-on.
- **HEIC photos and camera RAW files** (`.heic`, `.heif`, `.hif`, `.cr2`, `.cr3`, `.nef`, `.arw`, `.dng`, `.raf`)
  are now photos by default, with thumbnails and a picture in the viewer. If an administrator changed the list of
  photo extensions, add them to it ([Picture formats](user-guide/picture-formats.md#these-formats-on-an-existing-install)).
  The next scans read the size of these files, and the **Read photo details** task reads their details. The pictures
  shown for them take up to 2 GB in the thumbnail cache folder.
- **Proxy sign-in** is new and off. Nothing changes until an administrator turns it on under System › Proxy sign-in
  and names the proxy in `Sfe:Security:TrustedProxies`.
- **Network drive (WebDAV)**: the Administrators group of every space gets the new right `files.webdav` once. The
  network drive stays off in every space until an administrator turns it on (`Sfe:WebDav:Enabled`).
- **Public shares get two tables** (`PublicShares` and `PublicShareItems`, added by the update's migration; on
  SQLite at start). The Administrators group of every space gets the new rights `files.share` and `shares.manage`
  once, and the Users group gets `files.share`. Public shares stay off in every space until an administrator turns
  them on.
- **Links that receive files** add six empty columns to the `PublicShares` table (migration `PublicShareDrops`; on
  SQLite, SFE adds them at start). The links that you have keep working as they are.
- **Links to a collection** add an empty column, `CollectionId`, and an index to the `PublicShares` table (migration
  `PublicShareCollections`; on SQLite, SFE adds them at start). The links that you have keep working as they are.
- **Folder orders get a table** (`FolderOrders`, added by the update's migration; on SQLite at start), and the
  Administrators and Users groups of every space get the new right `account.folderOrder` once. Nothing changes
  until an account keeps an order for a folder.
- **Quick links can hold searches.** The update adds four empty columns to the `QuickLinks` table (on SQLite, SFE
  adds them at start). The quick links that you have stay as they are. A browser tab that still shows the earlier
  version shows a saved search as a link to the folder that the search looks in, until you reload it.
- **Favourites and ratings.** The update's migration adds a table for each account's favourites (`FileMarks`) to
  each space's database, and an empty column for the rating of each file (`Rating`, with its index) to the `Files`
  table. It also adds an empty column to `MissingFiles` and `TrashEntries`, and two tables (`MissingFileFavourites`,
  `TrashFavourites`), so that ratings and favourites last as long as tags do. On SQLite, SFE adds them at start. Creating the index can take a moment on a large library. The Administrators
  and Users groups of every space get the new rights `account.favourites` and `files.rate` once. Nothing else
  changes until an account adds a favourite or rates a file.
- **Passkeys.** The update's migration adds a table, `Passkeys`, to the accounts database (on SQLite, SFE adds it at
  start). Nothing changes until an account adds a passkey. Once it has one, a sign-in with its password asks for a
  passkey as the second step.
- **What you watched.** The update's migration adds a table, `PlaybackStates`, to each space's database (on SQLite,
  SFE adds it at start). It keeps how far each account played each video and audio file. The Administrators and
  Users groups of every space get the new right `account.playback` once. Nothing else changes until someone plays a
  file.
- **What you read.** A second migration adds an empty column, `Place`, to `PlaybackStates` (on SQLite, SFE adds it
  at start). It keeps the exact place where each account stopped in an EPUB book. The same rows keep how far each
  account read each PDF. Nothing else changes until someone reads a document.
- **Activity.** The update's migration adds a table to each space's database: `ActivityEntries` (on SQLite, SFE
  adds it at start). The Administrators and Users groups of every space get the new right `activity.view` once. From
  the update on, SFE keeps what is done to the files of each space, for 90 days; the activity starts empty, and the
  first scan after the update adds a line for each folder where it finds new files
  ([Activity](user-guide/activity.md#how-long-the-activity-is-kept)).
- **Administrators may change files.** The Administrators group of every space gets the file management rights
  once: `files.createFolders`, `files.createFiles`, `files.rename`, `files.move`, `files.copy`, `files.compress`,
  `files.extract`, `files.upload`, `files.delete` and `files.deletePermanently`. Until now, no group had them unless
  an administrator gave them. The other groups keep the rights that they have. If the members of the Administrators
  group should not change the library's files, take these rights away from the group after the update: SFE doesn't
  give them back. The rights that are switched off for a space (for example with **Files read-only**) or for the
  whole server (`Sfe:Rights:Disabled`) stay switched off.
- **Video markers.** The update's migration adds a table, `VideoMarkers`, to each space's database (on SQLite, SFE
  adds it at start). The Administrators and Users groups of every space get the new right `files.markers` once.
  Nothing else changes until someone marks a moment in a video. The subtitles that SFE takes out of videos are kept in
  a new folder, `subtitles`, of the cache folder, next to the trickplay frames.
- **Descriptions.** The update's migration adds three tables to each space's database: `FileNotes`,
  `MissingFileNotes` and `TrashNotes` (on SQLite, SFE adds them at start). The Administrators and Users groups of
  every space get the new right `files.describe` once. Nothing else changes until someone writes a description.
- **Collections.** The update's migration adds three tables to each space's database: `Collections`,
  `CollectionItems` and `MissingFileCollectionItems` (on SQLite, SFE adds them at start). The Administrators and Users
  groups of every space get the new right `collections.edit` once. Nothing else changes until someone makes a
  collection.
- **Scans check the health of files.** The update adds an empty column, `HealthFlags`, to the `Files` table of
  every space (on SQLite, SFE adds it at start). Scans fill it as they go: they check each file's name, and the first
  bytes of its content when the file is a picture, a video or an audio file. A file that is already in the index gets
  this check at the next scan of its folder. For that file, the scan reads the first 189 bytes of the file once, even
  when the file hasn't changed. So the first scan after the update writes every file's row and can take a little
  longer. Until then, the searches `health:badext` and `health:name` and the [Library health](user-guide/library-health.md)
  page don't count these files. To check every file sooner, scan the whole library
  ([Scanning](user-guide/scanning.md)).
- **Photo details.** The update adds eight empty columns to the `Files` table of every space (`TakenAt`,
  `TakenAtOffset`, `CameraMake`, `CameraModel`, `Latitude`, `Longitude`, `Iso`, `DetailsVersion`) and two indexes.
  On SQLite, SFE adds them at start. Creating the indexes can take a moment on a large library. From then on, scans
  read the date taken, the camera and the place of each new or changed photo and video. For the photos and videos
  that are already in the index, a new background task, **Read photo details**, starts by itself about two minutes
  after the space starts. It reads the start of each of these files once, one file at a time, so on a large library
  it can run for some hours. You can browse and search meanwhile, and you can cancel the task in
  [Background tasks](administration/background-tasks.md): the next start goes on from where it stopped.
- **On this day.** The update also adds a column `TakenMonthDay` to the `Files` table, with an index. The database
  computes it from the date taken, so it needs no scan. On SQLite and SQL Server, adding it is quick, and creating its
  index can take a moment on a large library. On PostgreSQL, the database writes the whole `Files` table again once
  to add it, which can take a few minutes on a library of millions of files.
- **Similar pictures.** The update adds two empty columns to the `Files` table of every space (`PictureHash`,
  `PictureHashVersion`) and two indexes. On SQLite, SFE adds them at start. A new background task, **Picture
  fingerprints**, starts by itself about two minutes after the space starts, and after each scan. It makes the
  fingerprint of every picture from its thumbnail, one picture at a time. A picture that has no thumbnail yet gets one
  first, so on a large library the task can run for many hours, and the thumbnail folder grows as if every picture
  had been shown once (about 20 to 40 KB for each picture). You can browse meanwhile, and you can cancel the task in
  [Background tasks](administration/background-tasks.md): the next start goes on from where it stopped.
- **Ratings written in files.** When SFE reads a file's details for the first time, and nobody has rated the file in
  SFE, it takes the rating that another program wrote in the file (XMP or Windows, 1 to 5 stars). SFE never
  changes a rating that someone gave in SFE, and it never writes ratings into the files.
- **The picture editor's Save a copy asks where the copy goes** when the folder for edited pictures is set. A program
  calling `POST api/v1/editor/images` without `place` saves as before, in that folder.

## To 2.0

- **Links leading out of a library are read-only on new installs** (`Sfe:Security:LinksOutsideLibrary`: `ReadOnly`,
  written by the setup). An existing install keeps writing through them (`Follow`); the exposure check proposes
  `ReadOnly` on a server for others.
- **Second steps get a table** (`SecondSteps`): nothing changes until an account turns one on. Its secrets need the
  server's keys (`data/keys`): restoring a backup without them turns second steps into something only an
  administrator can turn off.
- **Sessions get a table** (`Sessions`): browsers signed in before the update stay signed in; each gets its row at
  its next request.
- **Share links get a table** (`ShareLinks`, added by the update's migration; on SQLite at start). Links given to
  external players before the update work until they expire, but aren't listed on My account › Share links.
- **New passwords follow stricter rules**: never one of the 10 000 most used passwords nor the account's name, and at
  least 12 characters for administrators (`Sfe:Security:AdministratorMinimumPasswordLength`). Passwords set before
  keep working; signing in with one that breaks the rules shows a notice asking to change it.
- **File fingerprints are made again.** SFE 2.0 fingerprints a file by its first and last megabyte and its size
  (before: its first megabyte only), so files that differ only at their end are no longer listed as duplicates. The
  update clears the fingerprints of before in every space's index (on SQLite when the space first starts); each
  file gets its new one from the next scan of its folder, which reads up to 2 MB of each file once, like a first
  scan. Until then, [duplicates](administration/duplicates-and-moves.md#duplicates) leaves those files out (the page
  counts them) and a tagged file missing since before the update is recognised by its name, size and date
  (**Recognise files without a fingerprint by name**) rather than its content. Programs reading
  `api/v1/duplicates` (or `DuplicateGroup.Fingerprint` in Sfe.Client) get values of the new form, `2:`
  followed by 32 hexadecimal digits.
- **PostgreSQL** can hold the index and accounts ([Database](configuration.md#database)), for new installs: an
  existing SQLite or SQL Server install stays on its database (moving one over is not supported).

## To 1.87

- The accounts' database gets a new table, `HomeFolders` (each account's own [home folder](user-guide/browsing.md#home-folder)),
  and the groups a new empty column, `HomeFolder` (their members' default), made by the update page; nothing else
  changes in the databases or the settings file.
- The accounts' database also gets a new table, `RecentFiles` (the files each account opened lately, for the
  dashboard), empty until files are opened.
- The groups Administrators and Users of existing spaces get the new rights `account.homeFolder` and
  `account.recentFiles` once, at the update; guests don't. Nobody has a home folder until one is chosen or a group
  is given one.
- SFE's address alone now opens the [dashboard](user-guide/browsing.md#dashboard) (bookmarks of a folder still open
  it). To keep the top of the library for everyone, set **Start page** to **Top of the library** in each space's
  settings (Interface › Browsing), or `Sfe:Browse:StartPage` to `Root` in the configuration; each user may still
  choose their own.
- A new setting, `browse.dashboard`, holds the dashboard's cards: empty (SFE's own layout) until an account
  [arranges](user-guide/browsing.md#arranging-the-dashboard) its dashboard or an administrator saves one for the space.
- Each space's index gets two new tables, `SyncJobs` and `SyncRecords` (saved sync jobs and what they wrote), empty
  until a job is saved; a job's dry run and a mirror run's list of deletes are files in `sync/` of the space's cache
  folder. The Administrators group of existing spaces gets the new right `sync.manage` once. The table
  `TaskSchedules` gets a column `JobId` (the sync job a schedule runs; empty for the other schedules).

## To 1.86

- Each space's index gets new tables for the connections' index (empty until a connection is opened), and their
  indexes for listing and searching a connection's files; on a large index they are made in a moment, the existing
  rows are not touched. The next sync of each connection fills the names' sort keys of what it had indexed already.
- The API moves to `/api/v1/…`. Programs and scripts calling the old `/api/…` addresses keep working until SFE 2.0;
  their answers carry a `Deprecation` header, and the server's log names each caller once a day: move them to
  `/api/v1` ([API](reference/api.md#the-old-addresses-api)).

## To 1.84

- New rights `files.extract` (extracting archives) and `files.compress` (making zips in the library), given to **no
  group**, as for 1.55: tick them for the groups that may write archives' files into the library
  ([Archives](user-guide/archives.md#extracting)) or zips into it ([Compress](user-guide/managing-files.md#compress-into-a-zip)).

## To 1.83

- **Flash movies** (`.swf`) now open in the viewer, played by Ruffle, which comes with SFE: they used to be only
  downloaded. Nothing to do; to keep them downloaded only, turn off **Play Flash movies** in
  [Playback](administration/playback.md#flash-movies) (`Sfe:Player:Flash`). The packages are about 29 MB larger
  (Ruffle's WebAssembly).

## To 1.82

- SFE's **work files** (the trash, unfinished uploads) now go to the server's data folder by default, no longer to a
  hidden `.sfe` folder in the library. The spaces of your install keep theirs in the library: the update gives each
  space that used the default its own **Where SFE keeps its work files** = **In the library**, so nothing moves and
  deleting stays as fast. Only spaces created after the update, and new installs, start on the server
  ([file management](administration/file-management.md#the-work-folder)). A value set in the configuration or on the
  server's settings page is left as it is.
- With `Sfe:Database:MigrateOnStartup` set to `false`, the same happens at the first start of 1.82;
  `work-folder-kept.txt` beside the settings file then records it, so that later spaces get the new default.
- `Sfe:KeepAlive:Method` `Touch` writes in the work folder only when it is in the library: on spaces using the server's,
  it reads the folder instead ([keep alive](administration/keep-alive.md)).

## To 1.81

- The index gets a new table for the **default tags** of folders (and a column of the trash); nothing changes for the
  files already tagged.
- The Administrators and Users groups of every space get the new right `tags.folderDefaults`
  ([default tags](user-guide/tags.md#default-tags-of-a-folder)).
- A **right click** anywhere in SFE opens SFE's menu (with **Open in new tab**); **Shift** with the right click still
  opens the browser's own menu ([managing files](user-guide/managing-files.md#other-menus)).
- The sign-in cookie is named after the server's port when the address has one (`sfe.session-5000`), so that two
  servers on one computer don't sign each other out. Sessions of before keep working (renamed at the next visit);
  visitors without an account choose their space again once.
- The change feed sends a `ping` event instead of a comment when nothing happened for 25 s: nothing to change on a
  reverse proxy that already passed the feed.

## To 1.80

- **Excluded folders keep their index**: a folder in Administration › Scanning › What to scan › **Excluded folders** is
  no longer removed from the index by the next scan of its parent; what the index has of it stays as it is. A folder
  added there by hand and not scanned since keeps its files and tags in search. To forget one, use **Remove from
  index…** in the ⋮ menu while browsing it.
- The Administrators group of every space gets the new rights `index.exclude` (**Scans and previews…** of a folder) and
  `settings.keepAlive` ([Keep alive](administration/keep-alive.md), off until turned on).
- The **server commands** are gone: **Shut down server** and **Dismount drives** no longer show, and
  `Sfe:System:EnableShutdown`, `ShutdownCommand` and `DismountCommand` do nothing (they may stay in `appsettings.json`;
  remove them at will). Run such commands on the server's computer itself.

## To 1.78

- An **External** server no longer changes its library folder or ffmpeg from the web: what
  Administration › System › Installation saved before stays in `data/installation.json` and keeps working. To change
  it, set `Sfe__Root` / `Sfe__Thumbnails__FfmpegPath` in the server's environment, or `Sfe:Root` /
  `Sfe:Thumbnails:FfmpegPath` in `appsettings.json`.
- Fast sign-in stops on External servers (the setting stays, and works again if the server becomes Local).

## To 1.77

- **Local mode applies.** An install with no mode chosen is Local: only the computer it runs on opens it, and only
  administrators sign in (server administrators, members of a space's Administrators group). If people open it from
  other devices, or with accounts that are not administrators, switch it to **External**:
  - from another computer, SFE shows a page saying it is Local: **Sign in** as the server administrator, enter the
    setup code, choose **External** and save; or
  - on the server's own computer, in Administration › System › Installation; or
  - set `Sfe__Mode=External` in the server's environment (or `Sfe:Mode` in `appsettings.json`).
- Spaces open to visitors without an account are closed while the server is Local; they open again once it is
  External. Nothing changes in the databases.

## To 1.76

- SFE now has two **modes**, Local and External ([Installation](administration/system.md#installation)). An install
  upgraded from an earlier version has none chosen, and counts as **Local**. If people open it from other devices,
  choose **External** in Administration › System › Installation, or set `Sfe__Mode=External` in the server's
  environment. In 1.76 the mode is only recorded: each mode's limits come in the next versions. Nothing changes in the
  databases or the rights.

## To 1.73

- The web client carries pdf.js' worker, character maps and standard fonts (`pdfjs/`, about 2.5 MB more in the
  install). Nothing changes in the databases, the settings or the rights.

## To 1.69

- New setting `Sfe:FileTypes:Text` (empty: the viewer's own list of text files, as before). Nothing changes in the
  databases or the rights.
- An open text file asks the server for its version every 30 seconds while it is shown (`GET api/files/text/version`),
  reading the file again only when its size or date changed.

## To 1.68

- New settings `Sfe:Reading:…` (how text files read: the library's defaults, each account's own over them), with the
  defaults text files had so far: nothing to do. Changes made in a browser's reading settings stay in that browser.

## To 1.67

- The update adds a column to the trash's table (which entries are previous versions of files saved over). Nothing
  changes in the rights: saving over a text file needs `files.delete` and `files.createFiles` where the file is
  (`files.deletePermanently` instead when the space deletes for good), saving a copy `files.createFiles`; see
  [Editing text files](user-guide/editing-text.md).
- Previous versions kept in the trash take disk space until it is emptied or purged (**Days in the trash**,
  [File management](administration/file-management.md#settings)).

## To 1.63

- Duplicates removed now go to the trash, where they keep taking disk space until it is emptied or purged
  (**Days in the trash**, [File management](administration/file-management.md#settings)). Nothing changes in the
  databases or the rights.
- The pin and copy buttons on folders and files moved into the item menu (**Add to quick links**, **Copy full path**).

## To 1.62

- New right `files.createFiles` (empty files), given to **no group**, as for 1.55.
- Open listings keep a connection to the server (`GET /api/files/changes`, server-sent events) to hear of folders
  changed elsewhere. Behind a reverse proxy it must not be buffered: nginx is told so by the response
  (`X-Accel-Buffering: no`); other proxies may need response buffering off for that path. Nothing changes in the
  databases.

## To 1.61

- A right click on a file or folder now opens SFE's item menu for everyone who may browse (it has **Properties**);
  **Shift** with the right click still opens the browser's own menu. Nothing changes in the databases or the rights.

## To 1.60

- Whoever may download files (`files.download`, members by default) may now download several files or a folder as a
  zip. To keep a group from downloading whole folders, take that right away (they can then download no file at all),
  or set **Largest zip to download** ([File management](administration/file-management.md#settings)). Nothing changes
  in the databases.

## To 1.59

- New right `files.upload`, given to **no group**, as for 1.55. Unfinished uploads are kept in the work folder
  (`uploads`); nothing changes in the databases.
- Changing **Where SFE keeps its work files** while uploads are unfinished leaves them where they were: they are no
  longer listed, and their files can be deleted by hand.

## To 1.58

- New rights `files.move` and `files.copy`, given to **no group**, as for 1.55. Nothing else changes: moves and copies
  keep no data of their own (the panel's list of recent ones lives in the server's memory).

## To 1.57

- Every space's index gets two new, empty tables for the trash, `TrashEntries` and `TrashTags` (SQL Server: a
  migration; SQLite: new tables in the same file), created by the update page.
- New rights `files.delete` and `files.deletePermanently`, given to **no group**, as for 1.55.
- A new background task, **Trash purge**, appears in Background tasks; it has nothing to do until something is deleted.

## To 1.55

- New rights `files.createFolders` and `files.rename` ([managing files](user-guide/managing-files.md)): given to **no
  group**, so nothing changes until an administrator ticks them for a group. `settings.files` (the new
  [File management](administration/file-management.md) settings) goes to the Administrators groups.
- The name `.sfe` at a library's root is now SFE's own (its work folder, for the trash and uploads of later versions):
  a folder of that name already there is no longer listed, scanned or reachable; rename it on the server's disk if
  you need it.
- To create folders and rename, the server's account needs write access to the library (see
  [Installation](installation.md)).

## To 1.52

The accounts' database gets a new, empty table, `FolderRules` (rules saying who may see or change each folder, for
a later version), created by the update page (SQL Server: a migration; SQLite: a new table in the same file). Nothing
else changes: every right still applies to the whole space.

## To 1.48

Nothing changes in the databases or settings. An install that already has accounts keeps asking for the setup code
everywhere; only a new install opened on the server's own computer skips it. **Fast sign-in** stays off until you turn
it on (Administration › System › Start-up).

## To 1.47

Security changes; nothing changes in the databases.

- **The setup code SFE made itself is renewed** by the update (1.46 also wrote it to the server's log). The next time
  one is needed (the next update, a recovery), a new one is shown in SFE's window and kept in `data/setup-code.txt`. A
  code you set in the configuration (`Sfe:Setup:Code`) is not touched.
- **Administration › System › Installation** needs a signed-in server administrator as well as the setup code.
- **ffmpeg** set on that page must be named `ffmpeg` (`ffmpeg.exe`) and be outside the spaces' folders; one already
  saved keeps working.
- **Files of a library that a browser could run** (`.html`, `.svg`, `.xml`…) are downloaded instead of opened in a
  tab; pictures, videos, audio and text open as before.
- **Sign-in:** wrong passwords now block the address they come from for that account, not the account (`MaxFailedSignIns`,
  `LockoutMinutes`); the account itself is locked only after 50 failures from all addresses
  (`Sfe:Security:AccountLockoutFailures`). A locked-out administrator recovers the account from the sign-in page with
  a code shown in SFE's console ([Locked out](first-start.md#locked-out-or-lost-administrator-password)).
- **Behind a reverse proxy** on the same computer, SFE now uses the visitor's address and scheme it forwards. A proxy
  on another computer must be named in `Sfe:Security:TrustedProxies` (see
  [Installation](installation.md#reaching-it-from-outside-https-and-a-reverse-proxy)).
- The server's [log](administration/logs.md) gets the severity **Security warning** (failed sign-ins, lockouts, wrong
  setup codes, recoveries…). Entries logged before the update keep their level (**Warning**).
- Files of SFE's own folders (keys, setup code, databases, settings) are never served as files of a library, even
  when a space's folder holds them or a folder link leads there.

## To 1.46

- The accounts' database gets a new table, `LogEntries` (the server's [log](administration/logs.md)), created by the
  update page. What the server logs while the update waits is kept in memory and written once it is done.
- The Administrators group of every space gets the new rights `logs.view` and `settings.logs` once, at the update; a
  group made by hand gets them only if you add them.
- Log entries are kept 30 days by default; nothing is written to files unless you turn it on. Nothing changes in the
  settings file.

## To 1.43

- **No file to edit for the setup code any more:** when the configuration sets none, SFE makes one and keeps it in
  `data/setup-code.txt` (shown in its window or log). An install that kept its `Sfe:Setup:Code` keeps using it; one
  that removed it finds the code for this update page in that file.
- The library folder, the listening address and the ffmpeg path can be changed on the new
  [Administration › System › Installation](administration/system.md#installation) page (with the setup code). Values
  you set in `appsettings.json` stay as they are; those set by environment variables or the command line keep winning.
- **From source (IIS, systemd from `dotnet publish`):** the repository's `src/Sfe.Api/appsettings.json` is now neutral
  (library root `~`, SQLite). If you deployed it with your own values in it, keep your file when you publish over it,
  or move those values into `appsettings.Local.json` next to it, which is read after `appsettings.json`. Portable
  packages are not concerned (their `appsettings.json` is kept, as before).
- Nothing changes in the databases or the settings file.

## To 1.42

- The accounts' database gets a new table, `QuickLinks` (the sidebar's [quick links](user-guide/browsing.md#quick-links)),
  created by the update page; nothing else changes in the databases or the settings file.
- The groups Administrators and Users of existing spaces get the new right `account.quickLinks` once, at the update;
  guests don't. A group made by hand gets it only if you add it.

## To 1.40

- The thumbnail and trickplay caches get a new folder layout (two levels of folders named after a hash, instead of one
  folder per folder of the library). The update page moves what is already there: nothing is rendered again, and on a
  large cache this step takes a few minutes (the page shows its progress). A cached file that can't be moved (e.g. open
  in another program) is listed on the page and rendered again when needed.
- Nothing changes in the databases or the settings file.

## To 1.39

- Videos the browser can't play are now converted by the server while they play, when ffmpeg is found
  ([Playback](administration/playback.md#videos-converted-by-the-server)); turn it off with **Convert videos: Never**
  (`Sfe:Streaming:Mode` = `Off`). The groups Administrators and Users of existing spaces get the new right
  `files.stream` once, at the first start; guests don't.
- Nothing changes in the databases or the settings file.

## To 1.37

- The first start of 1.37 shows the update page above (installs before it recorded no version). The accounts'
  database gets a small `ServerProperties` table with the version (SQL Server: a migration; SQLite: a new table).

## To 1.36

- The index gets an indexed `Pixels` column (width × height, computed by the database) and an index on durations, for
  the new Duration and Resolution sorts of searches (SQL Server: a migration; SQLite: added on start-up). The values
  come from what scans already read: no scan is needed. On a large SQLite index, that first start takes a little
  longer while the indexes are built (the log says so).

## To 1.35

- The rights added by 1.35 (`files.edit`, `settings.editor`, for the [picture editor](user-guide/picture-editor.md))
  are given once, at the first start, to the built-in groups of every existing space as a new space would have them:
  Administrators and Users may edit pictures, Administrators change the editor's settings. Take them away afterwards
  if you wish: later starts don't give them back.
- The accounts' database gets one new column (SQL Server: a migration; SQLite: added on start-up).

## To 1.34 (accounts)

- After the upgrade, **set a setup code** and create the administrator ([First start](first-start.md)): until then the
  app only shows the setup page. Your index, tags, thumbnails, trickplay and settings are kept: they become the first
  space's.
- The accounts' tables are added to the existing database on the first start (SQL Server: a migration; SQLite: new
  tables in the same file).
- Excluded folders and trickplay folders move from the server's settings file to the first space's settings (the log
  says so); everything else in `settings.json` keeps applying as the server level.
- Media players opened with ▶ now get links that expire (see [External player](user-guide/video-player.md#external-player)).
- Browsers keep their own theme and search history as before.

## To 1.33 (durations)

Durations of videos and audio files are new in 1.33. The database gets its new column on start-up, and the next scan
of each folder reads the duration of the videos and audio files already indexed, once: expect that scan to take about
as long as the first scan of those files did. Until then, their duration is unknown (not shown, not found by `d:`).

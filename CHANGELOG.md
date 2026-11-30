# Changelog

What each version of SFE added or fixed. What an upgrade changes for an existing install (database, settings, first
scan) is in [docs/upgrading.md](docs/upgrading.md).

## Unreleased

### Added

- **Sync jobs (API first)**: an administrator can save a sync job, which copies the changes of a folder to another
  place (a folder of the library or of a connection, either way, or between two connections), and run it by hand
  from **Administration › Background tasks › Sync jobs** (or through `api/sync-jobs`). A run copies new files, replaces files changed at the source (the
  old copy to the target's trash), leaves alone and reports files changed at the target since the job wrote them, and
  takes as its own the files already there and the same. A job can also **mirror** its folder: after the whole
  source was walked, what the source no longer has is deleted at the target (to its trash). Deletes are held when a
  folder of the source could not be read, when the source is found empty while the last run saw files (a disk not
  mounted), or past the job's limits (a share of the target's files, 50 % by default from 10 files on, and a
  number); a run can be told to go ahead. Name patterns (`*.tmp`, `Cache/**`) are left out at both sides. A
  **dry run** writes nothing and lists, page by page, what a run would copy, replace and delete. SFE keeps a record of
  what each job wrote, since dates differ from one place to another. A target without a trash (WebDAV, SFTP, FTP)
  needs a tick saying that what the job replaces or deletes there is gone for good. Each run is in the task history
  (task **Sync job**). New right `sync.manage`, given to the Administrators of existing spaces; new tables
  `SyncJobs` and `SyncRecords` (SQL Server migrations; added to SQLite files at start).
  The page lists the jobs with their folders, mode and last result (or their run, with **Stop**), and makes or
  changes one in a sheet: the two folders picked by opening the places and their folders, the mode, a mirror's
  limits, the patterns left out. **Dry run** opens its list when it ends; **Run and delete** appears once a
  mirror's deletes were held.
  Jobs can be **scheduled** (**Schedule** on the job: once, repeatedly, every day or on some days); a scheduled run
  has the rights of the job's owner, and one that can't start (a connection to sign in to again, the owner no longer
  allowed) is a failed run of the history saying why. A job's end is told in the notifications of whoever started
  it, and a failure to everyone who sees the tasks. New column `JobId` of `TaskSchedules` (SQL Server migration;
  added to SQLite files at start).

- **FTP connections**: FTP is a new kind of connection (a NAS, a web host, vsftpd, FileZilla Server…), with nothing
  to set up on the server: each person types the server's name or address (with its port and a folder if needed;
  `ftps://` for a server securing its connections from the first byte), a user name and a password. Connections are
  secure (FTPS) unless the person ticks **Plain FTP** for a server without TLS on a network they trust. A server
  whose certificate the computer running SFE doesn't trust (one a NAS made itself) shows its fingerprint on the first
  try, for the person to check and copy back into **Server's certificate**: nothing is sent before; SFE keeps it and
  asks to sign in again if the server ever shows another untrusted one. Files are sent in passive mode, always to the
  server's own address. Everything an SFTP connection does (browse, open, play with seeking, download, new folders,
  renames and moves, deletes **for good**, uploads part by part with the file's date, copies inside as transfers,
  sessions reused and recovered), without the disk's space. The sign-in form can now show a box to tick
  (`SignInFieldType` gains `check` in the API). Nothing changes for existing installs.

- **SFTP connections**: SFTP is a new kind of connection (a NAS, a computer running OpenSSH, SFTPGo…), with nothing to
  set up on the server: each person types the server's name or address (with its port and a folder if needed), a user
  name and a password or a private key (pasted whole; with its passphrase). The first try shows the server's key for
  the person to check and copy back into **Server's key**: nothing is sent to the server before; SFE keeps the key and
  asks to sign in again if the server ever shows another. Files are browsed, opened, played with seeking and
  downloaded, with the disk's space when the server tells it; folders are made, items renamed and moved on the
  server, deleted **for good** (the delete dialog says so), and files uploaded straight to the server part by part.
  SFTP can't copy: a copy inside an SFTP connection is done by SFE as a transfer, each file read and written again
  (in the operations panel, with name questions and Retry; also through `api/files/jobs/transfer` naming the
  connection on both sides, and Sfe.Client's `CopyAsync`). Sessions with the server are kept open
  for 2 minutes and reused, at most `Sfe:Connections:SessionsPerServer` (4) at once per account of the server; a
  connection lost during an operation is opened again and the operation goes on (a download where it stopped, a
  change never made twice). Nothing changes for existing installs.

- **Nextcloud connections**: Nextcloud is a new kind of connection, with nothing to set up on the server: each person
  types their Nextcloud's `https://` address (any address of it copied from the browser works), their user name and
  an app password; SFE finds the account's files. Everything a WebDAV connection does, plus: deleted items go to
  Nextcloud's deleted files (kept there for a while, restored at Nextcloud), files show Nextcloud's previews as
  thumbnails, and folders and files shared with the account for viewing only are shown read only. Items keep their
  folder rules and index rows across renames made elsewhere (Nextcloud's file ids). Nothing changes for existing
  installs; WebDAV connections to a Nextcloud keep working as they are.

- **WebDAV connections**: WebDAV is a new kind of connection (a NAS, a web host, Nextcloud or ownCloud through their
  WebDAV address), with nothing to set up on the server: each person types the folder's `https://` address, a user
  name and a password, checked with the server when connecting. Files are browsed, opened, played with seeking and
  downloaded (several as a zip), with their size and date, and the space's quota when the server tells it. Where the
  connection allows it, folders are made, items renamed, moved and copied on the server itself, and deleted **for
  good** (WebDAV has no trash: the delete dialog says it can't be undone); files are uploaded and copied or moved to
  and from the library: as WebDAV takes a file in one piece, the parts wait on the SFE server's disk until the last
  one, then the file is sent. Thumbnails of pictures are made by the SFE server; the index lists every folder at
  each sync (WebDAV tells no changes). A server on this computer or its network is called only with
  `Sfe:Connections:AllowPrivateAddresses` in the configuration. Nothing changes for existing installs; the parts
  of uploads wait in `connection-spools` beside the setup code. Fixed for every kind: a request's body taking more
  than a minute to send (a large upload part on a slow line) is no longer cut.

- **Google Drive connections**: Google Drive is a new kind of connection, set up on Administration ›
  Connections › Providers with the client ID and secret of an OAuth client made in Google Cloud's console. A
  connection shows **My Drive** and the **Shared drives** the account sees; files are browsed, opened, played with
  seeking and downloaded (several as a zip), with their size, date and md5. Items of one name in a folder show the
  start of their id in their name so each opens apart. Where the connection allows it, folders are made, items
  renamed, moved, copied (a folder file by file) and deleted into Google Drive's trash, files uploaded (resumable,
  in parts) and copied or moved to and from the library; a name already taken asks keep both, replace or skip.
  Pictures, videos, PDFs and Google Docs show Google Drive's thumbnails (with a picture's size and a video's
  length), and the space's index follows what changes in Google Drive itself instead of listing it again: a folder
  renamed or moved there keeps its files' tags, one moved in is listed. Google Docs can't be opened yet. The help
  has a guide from start to finish: Administration › Connecting a Google Drive, step by step.
  Administration › Connections › Providers now shows one tab per kind instead of one after another.
  Nothing changes for existing installs. API: a provider's setup tells `appSecretRequired`; the settings have
  `connections.google-drive.clientId` (`Sfe:Connections:google-drive:ClientId` and `ClientSecret` in the
  configuration).

- **Kinds and levels of connections are ticked, not typed**: Administration › Connections › Settings lists the
  kinds this server knows as checkboxes (**All kinds** when none is ticked) and the levels as **Only me**, **This
  space** and **The server**. A kind saved earlier that the server doesn't know is shown marked and kept until
  unticked; adding one it doesn't know is refused. Nothing changes for existing installs: the settings keep their
  values.

- **API: every kind of connection and how it is set up**: `GET api/connections/providers` lists the kinds this
  server knows, set up or not, and each kind's setup (`…/providers/{kind}`) now tells whether it is allowed, its
  icon and the settings of its app (Dropbox's app key: key, label, hint, pattern, value). Nothing changes for
  existing installs: `connections.dropbox.appKey` and `Sfe:Connections:Dropbox:*` are read as before.
- **The add-a-connection wizard sets up a kind on the way**: server administrators also see the kinds allowed but
  not set up yet; picking one adds a step typing the settings of its app (Dropbox's app key), saved for the server
  when the sign-in begins. API: `POST api/connections/authorize` takes `app` (needs `server.settings`).

- **Sfe.Client: one file API for the library and connections**: `sfe.Files` and `sfe.Connections[id].Files`
  are both an `ISfeFileStore`, with the same calls, results and exceptions, so a program written once works on
  both; through it a connection's moves and copies answer a job too (one that has ended, done by the provider at
  once), and `GetCapabilitiesAsync` tells what a place can't do (a part of a file, uploads, moves, clashes asked,
  SFE's trash). `sfe.Files.DownloadZipAsync` is new (the same as `sfe.Archives`'). Existing calls are unchanged.

- **Arranging the dashboard**: **Arrange** (the pencil at the top of the dashboard) moves cards up, down or to the
  other column, removes them and adds those left out; **Save** keeps the layout for your account on every device,
  **Use the space's layout** forgets it. Administrators (`settings.interface`) also save a layout for the space,
  shown to every account without its own. A new setting, `browse.dashboard` (`Sfe:Browse:Dashboard`), holds it;
  API: `api/config` answers `dashboard`.
- **Recent files** on the dashboard: the last files of the space you opened (in the viewer or a tab of their own),
  newest first, each opening in its folder (in the viewer when it has one); they follow files renamed or moved in
  SFE, and **Forget** empties the list. SFE keeps each account's last 50 per space. New right
  `account.recentFiles` (Administrators and Users). The dashboard's quick links to files now open the file too, not
  only its folder. API: `GET`, `POST`, `DELETE api/me/recent-files`.
- **Dashboard, the new start page**: SFE's address alone (a bookmark of the server, a new tab) opens a dashboard of
  cards: the top of the library (or the folder your files start in) with its folders, your home folder and quick
  links, the latest notifications, the tags last searched and viewed, the storage
  used and free, the uploads under way and the connections you may use (with those to sign in to again); for
  administrators, the index scan running or how the last one ended, the background tasks running or whose last run
  failed (each opening its log), and the keep-alive folders not answering. One column on phones. **Dashboard** in
  the ⋮ menu opens it; **Files** goes to the library. A new setting, **Start page** (Interface › Browsing, and each
  user's own), opens the home folder or the top of the library instead (`Sfe:Browse:StartPage`: `Dashboard`,
  `Home`, `Root`). Links to a folder or a search, and reloads, still open what they show. API: `api/config`
  answers `startPage`.
- **Home folder**: **Home**, at the top of the sidebar, opens your home folder in the space. **Set as home folder**
  in a folder's menu chooses it; an administrator may give a group's members one (**Home folder** in the group's
  page, `{user}` for each account's name: `Homes/{user}`). SFE never makes these folders: one not there shows faded.
  Choices and defaults follow a folder renamed or moved in SFE. New right `account.homeFolder` (Administrators and
  Users). API: `GET`, `PUT`, `DELETE api/me/home-folder`; groups take `homeFolder`.
- **Add a connection wizard**: makes a connection step by step: the kind of storage, who uses it (only you, or the
  space's groups you choose, to read only or to change its files too), its name and folder, then the sign-in at the
  provider. The connection and its groups are made together once the sign-in goes through: after Dropbox's page the
  browser comes back to the wizard's end (what was chosen is kept in the tab meanwhile, never a password). Opens
  from the administration search, **Step by step** next to the add buttons on the Connections page, and the
  getting-started list's **A connection** item. API: `POST api/connections/authorize` takes `groups` and
  `return`, and `validateOnly=true` runs its checks without signing in (a password is tried at the storage).
- **Share a folder wizard**: sets one folder rule step by step: a folder, a group or one account, and whether they
  don't see it, only read it or may change its files, with what they have there today shown before you choose. The
  end lists who has access to the folder now. Opens from the administration search, **Step by step** next to
  **New rule** on the Folder access page, and the getting-started list's **Folder access** item. API:
  `validateOnly=true` on `PUT api/access/folder-rules` runs a rule's checks without setting it (204).
- **Getting started**: the administration page's overview (on phones, the list of sections) starts with the first
  things to set up in a space: library folder, a group and its rights, folder access, an account, a connection. Each
  opens its page (or its wizard, once there is one) and is ticked by itself when done; only the items of your rights
  show. Its **✕** hides it in this browser, for your account and space, leaving a link to show it again while
  something is left. A new server's setup now ends on this page. API: `GET api/access/getting-started`.
- **Wizards**: administration jobs step by step, each step explained with a link to its help, nothing saved before
  **Finish**, a review of everything chosen first, and what was made with links to it at the end. Found by the
  administration search (under **Wizards**). The first one, **New space**, also opens from **Step by step** next to
  **New space** on the Spaces page: a folder of the server, a name, whether visitors come in. API: `validateOnly=true`
  on `POST api/tenants` runs the checks of a new space without creating it (204).
- **Help inside SFE**: the user documentation now comes with every package (Docker, portable, AppImage) and opens
  from **Help** in the ⋮ menu, in a new tab: its contents by part, a search over every page's titles and headings,
  links between pages kept in the help, your reading settings for prose. Each administration page has a **?** after
  its title opening the help about it, and the setup page links to the help about the first start. Signed-in
  accounts, visitors of spaces open to visitors, and anyone before the setup may read it; it works without the
  internet. API: `GET api/help` (pages, titles, headings), `GET api/help/files/{path}`.
- **Merge folders**: when a folder is moved, copied, extracted or transferred where a folder of the same name is, the
  operations panel offers **Merge** besides Replace, Skip and Keep both: what the folder holds goes into the one
  there, each name they share asked in turn (files replaced, skipped or kept both; folders merged again). A moved
  folder is removed once emptied (its own folder rules and default tags with it); what was left out stays in it. Not
  offered into the folder holding the one coming, through links, or where you may not write. API: the conflict word
  `merge` (`conflicts` of a request answers folder clashes only), `canMerge` on a job's `conflict`, `merged` on an
  item's result; Sfe.Client: `SfeConflictChoice.Merge`, `SfeJobConflict.CanMerge`, `SfeJobItem.Merged`.
- **Previous versions** of a file: **Previous versions…** in a file's menu (and **Show…** in its Properties) lists
  the versions kept in the trash when it was saved over (text and picture editors), newest first: **Open** one in a
  new tab, **Restore a copy** next to the file, or **Restore** it over the file (the content it had becomes a version
  in turn). Whoever may open the file sees them; they follow the file when it is renamed or moved. API:
  `GET api/files/versions?path=`, `GET api/files/versions/{id}/content`, `POST api/files/versions/{id}/copy`,
  `POST api/files/versions/{id}/restore`.
- **Undo with Ctrl+Z**: Ctrl+Z (⌘Z on a Mac) undoes your latest action in the tab, and **Undo** in the ⋮ menu shows
  what it would undo: renames, deletes to the trash, moves, removed duplicates, and now also copies into the library and
  new folders and files (they go to the trash, unless they changed since). The tab keeps your last 20 actions; nothing
  is kept across reloads, tabs or devices. A rename made in a connection is undone only while that connection is open.
- **Notifications**: the messages shown in the corner of the page are kept by a bell at the top right (library and
  administration pages), newest first, with their buttons: **Open** goes to the folder items went to (also after a
  reload), **Undo** while the page is open. The bell counts what you haven't seen: warnings, errors and what came while
  the page was in the background. Each browser keeps its own for each account and space, the last 200 for 30 days.
  Messages now have a level (done, warning, error) shown by their colour.
- **Background tasks in the notifications**: a scan, trickplay check, similar-video search, trash purge or connection
  index you started by hand tells you when it ends (done, cancelled or failed), also when it ended while the library
  page was closed or in the background; those who may see the background tasks are also told of every failed run.
  **Open** shows the run with its log in Administration › Background tasks › History (which now opens on a run from
  its address, `run=`). API: the change feed's `task` event, and `since` on `GET api/files/changes` for the runs
  that ended meanwhile (the server keeps the last 50 in memory).

- **Uploads checked piece by piece**: each piece of an upload carries its SHA-256 (`Content-Digest: sha-256=:…:`,
  RFC 9530), and the server compares it before keeping the piece (library and connections): a piece damaged on the way
  is sent again instead of landing in the file. The page and Sfe.Client send it; a piece without it is taken as
  before. API: problem type `chunk-digest` (400).
- **Read only shown**: a folder you can open but not change shows a **Read only** chip next to its counts, whose hint
  says why (the server's or the space's switch, a visitor or guest account, your rights, a folder rule, a read-only
  link, a read-only disk, or the server not allowed to write there); a lock marks the files and folders inside a
  writable folder that you can't change (a folder rule, or a file the disk marks read-only). The disk is asked as it is
  now, once per folder (kept 30 s), without writing anything. API: `readOnly` on `GET api/browse` (a reason word),
  on its items (a file the disk marks read-only) and on `access` and its `children`; Sfe.Client: the same in
  `Raw` models.
- **Access in Properties**: the properties of a file or folder of the library have an **Access** section: what you
  may do with it (open, download, save over, add files to a folder, rename, move, move to the trash), each refused one
  with its reason (the server's or the space's switch, visitor, your rights, a folder rule, a read-only link, the disk
  read-only or refusing the server, a file the disk marks read-only), the folder the rule deciding there is set on,
  and what the disk allows. In a folder the disk refuses (or behind a read-only link), the menu entries writing there
  (Cut, Rename…, Move to…, Delete…, the archive's, New folder…, New file…, uploads, Paste) are greyed out with that
  reason. API: `access` on `GET api/files/properties` (`actions`, `ruleFolder`, `disk`), the reason word
  `fileReadOnly`; Sfe.Client: the same in `Raw` models.
- **Read only on connections**: a connection's folders show the same **Read only** chip, and Properties the same
  **Access** section, with the connection's reasons: made read only, shared with your groups to read only, a folder
  rule, or the storage refusing changes (a Dropbox folder shared with the account to view only, asked once per folder
  and kept 30 s); such Dropbox folders and their files get a lock in listings read from Dropbox, and the menu entries
  writing in them are greyed out. API: `readOnly` on `GET api/connections/{id}/browse` and its items, `access` on
  `GET api/connections/{id}/files/properties`, the reason words `connection`, `level` and `provider`, `readOnly` on
  the usable connections and `readOnlyItems` in a provider's capabilities; Sfe.Client: the same in `Raw` models.

### Changed

- **Administration › Connections › Providers** replaces the Dropbox page: every kind of storage the server knows,
  marked **Offered**, **Not set up** or **Not allowed**, each with the settings of its app, its return address,
  secret and **Test**. Dropbox's **App key** is typed there now, no longer in the Settings tab (the setting and its
  value are unchanged).
- **The tag sidebar's "Most popular", "Last searched" and "I feel lucky" are off by default**, existing installs too:
  only **Last viewed** shows. Switch them back on for the space in **Administration › Tags › Settings** (**Show “Most
  popular”**, **Show “Last searched”**, **Show “I feel lucky”**; `Sfe:Tags:SidebarPopular`, `SidebarSearched`,
  `SidebarLucky`), or each for yourself in **My account › Settings › Tags**. Searches are still recorded while
  "Last searched" is hidden. The server no longer reads the lists switched off. API: `showPopular`, `showSearched`,
  `showLucky` on `GET api/tags/sidebar`.
- **New spaces are picked inside the first space's library folder** unless `Sfe:Tenants:UseAllowedRoots` is `true`:
  only then do the folders of `Sfe:Tenants:AllowedRoots` apply. Installs that already list `AllowedRoots` keep them
  (the switch left out counts as on when the list is set); set the switch to `false` to stop using them. The space
  editor and the New space wizard no longer name the setting.
- **Uploads into a connection go on** after the page is reloaded or the server restarts, as the library's do: the
  operations panel lists them again and the same file picked or dropped sends the rest. The server keeps their
  records in `connection-uploads` beside the setup code (the provider's upload session protected by the server's
  keys); those idle for 24 hours, or of a connection removed, are removed every 10 minutes and at start.
- Unfinished uploads not touched for **Keep unfinished uploads for** are now removed every 10 minutes and at start,
  not only when someone starts or lists uploads, so their pieces don't stay on the disk.
- A "for all" answer to a name clash now holds apart for clashes of two folders that could be merged and for the
  others: answering **Replace** for every file no longer replaces such a folder without asking.
- **Undo** after a move leaves out the folders merged (moving them back would take what the folder there held).
- **The page loads less before showing**: the dialogs of the listing (tags, rename, properties, compress…) and the
  video player page are downloaded separately, right after the page shows or when first opened (first download
  1.08 MB → 944 kB, 253 → 231 kB compressed).

### Fixed

- On narrow phones (up to 400 px wide), the search box shrank to a sliver once a search showed: the magnifier is
  left out there, and the **?** (search syntax) gives way to the explain button until the box is cleared.
- **Tags per sidebar section** set in your own settings now applies; the sidebar used the space's value.
- The sidebar's **space used and free** showed the disk of the library's folder everywhere; in a folder that is a
  junction, a mounted folder or a link to another disk (and the folders inside it), it now shows that disk's space,
  on Linux also for a disk mounted on a folder of the library (a Docker bind mount). It is also read again a moment
  after files are copied, moved, uploaded or deleted there through SFE, instead of after a few minutes. API:
  `GET api/storage` takes the folder shown as `path`.
- A copy (or a transfer from the library) of a file the server's account may not read said it "may not change
  files there", sending you to check the target folder; it now says the server's account may not read the file,
  naming it when it is inside a copied folder.
- **Requests made with an access token** (Sfe.Client, scripts) answer several milliseconds sooner: the server's
  settings were worked out again twice for each of them. Many small files uploaded through Sfe.Client go about three
  times as fast (13 to 42 files a second on a test computer).
- Linux and macOS: the folders created above a folder of the server's secrets (when the data folder is new) were
  readable by the other accounts of the computer; they are now for the server's account only, like that folder.
- The free space kept by copies, moves, extractions, uploads and transfers is checked on the volume the files really
  go to: a folder that is a junction, a mounted folder or a link to another disk is measured on that disk, not on the
  drive letter of its path. Libraries on a network share are checked too (they weren't), and on Linux and in Docker
  the library's own file system is checked, not the system's root. An upload is also checked on its target folder's
  volume, not only where its parts are kept.

## Earlier versions

- 1.x (1.33.0 to 1.86.0): [changelog/1.x.md](changelog/1.x.md)

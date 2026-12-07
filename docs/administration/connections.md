# Connections

**Connections** link SFE to storage outside its libraries: Dropbox, Google Drive, Nextcloud, WebDAV servers (a
NAS, a web host), SFTP servers (a NAS, a computer running SSH), FTP servers (FTPS, or plain FTP on a network you
trust) and S3-compatible storage (Amazon S3, Backblaze B2, Wasabi, MinIO, Garage…), for now. For Dropbox and Google Drive, whoever runs the server registers an app at the provider once; a
Nextcloud, a WebDAV, an SFTP or an FTP server and an S3-compatible storage need nothing set up. Then people with the rights connect their account, or one
for a space or for the whole server. Google Drive's own documents (Docs, Sheets, Slides) can't be opened from SFE yet.

Connections are made, signed in to again and managed here; their files are browsed and downloaded
([browsing a connection](#browsing-a-connection)), changed and uploaded to where you may, copied and moved between a
connection and the library ([below](#between-the-library-and-a-connection)), and a space narrows what its groups do
in some folders with [folder rules](#folder-rules-of-a-connection). Its files are searched
([below](#searching-a-connection)) and tagged ([below](#tags-on-a-connections-files)) from the space's index of it.
There are no folder pictures or default tags of folders in a connection yet.

## Levels

| Level | Who uses it | Who adds it | Right |
|---|---|---|---|
| **Only me** | the account that added it, in every space it opens | that account, in **My account › Connections** | `connections.own` |
| **This space** | the space's groups chosen for it | the space's administrators | `connections.library` |
| **The server** | the spaces it is offered to, then their groups | the server's administrators | `connections.server` |

The three rights, and `connections.use` (to see and open the connections one is given), go to the **Administrators**
group of every space, never to guests ([rights](../reference/rights.md)): give `connections.use` to the groups that
should use a space's or the server's connections. A connection of one account stays private: the server's administrators see that it
exists and can remove it, never open or change it.

## Setting up a provider (server administrators)

![Administration › Connections › Providers](../images/admin-connections-setup.png)

**Administration › Connections › Providers** has a tab for every kind of storage this server knows (arrow keys move
between them), each marked **Offered** (people with the rights can connect), **Not set up** (its app is still to be
registered and typed here) or **Not allowed** (the **Kinds allowed** setting leaves it out). A kind reached through an app you register at the provider
shows that app's settings, the return address to register, its secret and **Test**. Its settings are server settings
(`connections.<kind>.<setting>`, `Sfe:Connections:<Kind>:<Setting>` in the [configuration](../configuration.md),
which can fix them).

### Dropbox

1. At Dropbox's App Console, create an app with **Scoped access** (the whole Dropbox, or an app folder only), and give
   it the permissions `account_info.read`, `files.metadata.read`, `files.content.read` and `files.content.write`.
2. In the app's settings at Dropbox, add the **Return address** this page shows to its redirect addresses, exactly as
   shown (**Copy** copies it). It is the address people reach SFE by; behind a proxy or under a sub-folder, open this
   page through that address. When Dropbox can't send people back to it, they sign in by copying a code instead.
3. Type the app's **App key** under Dropbox and **Save** (`connections.dropbox.appKey`). Dropbox is offered from then
   on.
4. The **app secret** is optional: sign-ins work without it. Typed here, it is kept by the server in a file only the
   server's account can read, never shown again, and not in [backups](system.md): type it again after restoring on
   another computer. `Sfe:Connections:Dropbox:AppSecret` in the [configuration](../configuration.md) wins over it.
5. **Test** checks the key and secret with Dropbox (without a secret, the first sign-in checks the key).

### Google Drive

A guide from start to finish, with what to click at Google and what to do when something goes wrong:
[Connecting a Google Drive, step by step](google-drive.md). In short:

1. In Google Cloud's console, make a project (or pick one), enable the **Google Drive API** in it, and set up its
   **OAuth consent screen** (Google Auth Platform): the app's name, your e-mail address, and the scope
   `https://www.googleapis.com/auth/drive` (all of the account's Drive). Add the accounts that will connect as test
   users, or publish the app: while it is **Testing**, Google ends every sign-in after 7 days and the connections then
   ask to be signed in to again. A published app that Google hasn't verified shows a warning on its consent page,
   which the person signing in can pass.
2. Under **Clients**, make an **OAuth client** of type **Web application** and add the **Return address** this page
   shows to its authorised redirect addresses, exactly as shown (**Copy** copies it). Google takes only `https`
   addresses, or `http://localhost`: open this page through the address people reach SFE by.
3. Type the client's **Client ID** (it ends in `.apps.googleusercontent.com`) under Google Drive and **Save**
   (`connections.google-drive.clientId`).
4. Type its **client secret** and **Save secret**: Google always asks for it, so Google Drive is offered only once it
   is set. It is kept like Dropbox's (never shown again, not in backups); `Sfe:Connections:google-drive:ClientSecret`
   in the [configuration](../configuration.md) wins over it.
5. **Test** checks the client ID and secret with Google.

### WebDAV

Nothing to set up: each person types the address of a folder on their WebDAV server, their user name and password
when connecting ([below](#adding-a-connection)). Its tab says so; **Kinds allowed** decides whether it is offered.

- SFE calls the server itself, over **https** only, with a certificate the server running SFE trusts.
- A server on this computer or its network (a NAS at home: a private address such as `192.168.…`) is refused unless
  `Sfe:Connections:AllowPrivateAddresses` is `true` in the [configuration](../configuration.md): on a server others
  reach, it would let them call what the network hides.
- `Sfe:Connections:AllowedHosts` (configuration) may name the only servers people may type, for WebDAV, Nextcloud,
  SFTP and FTP alike; and an account's failed sign-ins to providers wait after 10 in an hour.
- ownCloud works through its WebDAV address (`https://<host>/remote.php/dav/files/<user>/`), with an app password
  made in its security settings. For a Nextcloud, use the **Nextcloud** kind (below): it adds previews, its trash and
  folders shared for viewing only.

### Nextcloud

Nothing to set up either: each person types their Nextcloud's address, their user name and an **app password**
when connecting ([below](#adding-a-connection)). The same rules as for WebDAV apply: **https** only, a server on this
computer or its network only with `Sfe:Connections:AllowPrivateAddresses`.

- An app password is made in Nextcloud under **Personal settings › Security › Devices & sessions › Create new app
  password**. The account's own password works too, unless two-step sign-in is on; an app password can be revoked
  there without changing the account's.
- Compared with a plain WebDAV connection to the same server: deleted items go to Nextcloud's **Deleted files**,
  Nextcloud's previews are shown as thumbnails, and folders shared with the account for viewing only are shown read
  only.

### SFTP

Nothing to set up: each person types their SFTP server's name or address, their user name and their password or
private key when connecting ([below](#adding-a-connection)), and checks the server's key on the first try.

- Any server speaking SFTP works: OpenSSH (most NAS, Linux and macOS computers, Windows' own OpenSSH server), SFTPGo
  and others. rclone's `serve sftp` takes uploads in several parts only with `--vfs-cache-mode writes`, and even then
  not reliably: use another server for uploads.
- As for WebDAV, a server on this computer or its network (a private address such as `192.168.…`) is refused
  unless `Sfe:Connections:AllowPrivateAddresses` is `true` in the [configuration](../configuration.md).
- SFE keeps its sessions with the server open for 2 minutes after use and reuses them, and opens at most
  `Sfe:Connections:SessionsPerServer` (4) at once to one account of the server, whatever the number of connections
  using it: lower it for a server allowing fewer. When a session's connection is lost during an operation (the server
  restarted, the network cut), SFE opens a new one and goes on: the operation is tried once more (a change already
  made is not made twice) and a download or a video continues where it stopped. An upload's part cut halfway is sent
  again from where the file stands.

### FTP

Nothing to set up: each person types their FTP server's name or address, their user name and their password when
connecting ([below](#adding-a-connection)).

- The connection is **secure** (FTPS: TLS asked for on the usual port, 21, or from the first byte with an `ftps://`
  address, port 990), unless the person ticks **Plain FTP**: then the password and the files cross the network as
  they are, so only on a network you trust. A server offering no TLS is refused until it is ticked.
- A server whose certificate this computer trusts (one from an authority, for the name typed) connects at once.
  Most NAS make their own certificate: its fingerprint is shown on the first try, to be checked and typed back
  ([below](#adding-a-connection)).
- Any server speaking FTP works: vsftpd, Pure-FTPd, ProFTPD, FileZilla Server, SFTPGo, most NAS. Files are sent in
  passive mode, always to the address SFE connected to: a server behind a router must have its passive ports
  forwarded to that address.
- As for SFTP, a server on this computer or its network is refused unless `Sfe:Connections:AllowPrivateAddresses`
  is `true` in the [configuration](../configuration.md), and SFE keeps its sessions open for 2 minutes and reuses
  them, at most `Sfe:Connections:SessionsPerServer` (4) at once to one account, each doing one thing at a time (an
  FTP session can't do more). A session lost during an operation is opened again and the operation goes on. A
  video seeking in an FTP file opens a new session each time it jumps (FTP can't stop a download halfway otherwise).

### S3-compatible storage

There is nothing to set up. Each person types the address of the storage service, its region, the bucket and an
access key when they connect ([below](#adding-a-connection)). A connection shows the files of one bucket, or of one
folder of it.

- SFE calls the service itself, over **https** only. As for WebDAV, a service on this computer or its network (a
  MinIO on a NAS at home) is refused unless `Sfe:Connections:AllowPrivateAddresses` is `true` in the
  [configuration](../configuration.md), and `Sfe:Connections:AllowedHosts` can name the only services that people
  may type.
- The access key needs the right to list the bucket and to read, write and delete its files. A key that may only
  list and read gives a connection that you can browse, but every change fails.
- S3 has no real folders. A folder is the start of the names of the files in it (`Photos/2024/`). When SFE makes an
  empty folder, it writes an empty file named after the folder (`Photos/2024/`), as other tools do, and it keeps
  that file when the last item of a folder is moved or deleted, so the folder stays. Folders have no date.
- Because there are no folders, a folder that is renamed, moved or copied is made again: SFE asks the service to
  copy each file in it, then deletes the old ones for a move. SFE does this for folders of up to 1,000 files, and it
  deletes folders of up to 10,000 files. For a larger folder, work on smaller parts of it, or use the service's own
  tools.
- Names differ by case: `Photo.jpg` and `photo.jpg` are two files. Files whose names SFE can't show (names with two
  `/` in a row, or a part that is `.` or `..`) are left out of the listings.
- A file's date is the time when it was written to the storage, not the date that it had on your computer.
- Which address and region to type depends on the service:

| Service | Address | Region |
|---|---|---|
| Amazon S3 | `https://s3.<region>.amazonaws.com`, such as `https://s3.eu-west-3.amazonaws.com` | The region of the bucket, as the AWS console shows it (`eu-west-3`) |
| Backblaze B2 | The **Endpoint** that the bucket's page shows, with `https://` before it, such as `https://s3.us-west-004.backblazeb2.com` | The part of the endpoint after `s3.` (`us-west-004`) |
| Wasabi | `https://s3.<region>.wasabisys.com`, such as `https://s3.eu-central-1.wasabisys.com` | The region of the bucket (`eu-central-1`) |
| MinIO, RustFS | The address of the S3 API (often on port 9000), served over https | `us-east-1`, unless the server sets another region |
| Garage | The address of the S3 API (port 3900), behind a proxy that serves https | The `s3_region` of `garage.toml` (often `garage`) |

- On Amazon S3, SFE reaches the bucket at `<bucket>.s3.<region>.amazonaws.com`, unless the bucket's name holds a
  dot. Every other service is reached at `<address>/<bucket>`. On Backblaze B2, use an application key: its
  **keyID** is the access key ID, and its **applicationKey** is the secret access key. In Garage, make the key with
  `garage key create` and allow it on the bucket with `garage bucket allow --read --write`.
- SFE was tried with Garage and RustFS (a server like MinIO). Amazon S3, Backblaze B2 and Wasabi follow the same S3
  API, but they haven't been tried with SFE yet.

![Administration › Connections › Settings](../images/admin-connections-settings.png)

The **Settings** say whether connections are allowed at all, of which kinds and at which levels; `Sfe:Locked` in the
configuration can fix them. Kinds and levels are ticked:

- **Kinds allowed** lists the kinds this server knows. **All kinds** (nothing else ticked) allows them all, those a
  later version brings too; ticking kinds allows only those. A kind saved earlier that this server no longer knows (a
  name in the configuration, a provider taken out) stays ticked and marked **Not known to this server** until you
  untick it; a kind it doesn't know can't be added.
- **Levels allowed** ticks **Only me**, **This space** and **The server** ([levels](#levels)). With none ticked, no
  connection can be made or used; connections of a level unticked are kept but can't be used until it is ticked
  again.

## Adding a connection

![My account › Connections](../images/admin-account-connections.png)

**Add** (on My account; **Add for this space** or **Add for the server** on Administration › Connections) opens the
form: the kind, the name people will see, and the **folder** of the storage shown as the top of the connection (empty
for all of it).

![Adding a connection](../images/connections-add.png)

- **Sign in at the provider and come back here**: the browser goes to the provider (Dropbox, Google), you allow SFE
  in, and it sends you back to the connection's page.
- **Sign in at the provider and copy the code it shows** (Dropbox only): Dropbox opens in a new tab and shows a code;
  paste it in the form and **Connect**.
- **WebDAV** asks the folder's full address (starting with `https://`), the user name and the password: **Continue**
  checks them with the server and connects at once, or says what is wrong (the name or password refused, no folder
  at that address). The password is kept with the connection, protected by the server's keys, and never shown again;
  when it changes at the server, **Sign in again** with the new one.

![Adding a WebDAV connection](../images/connections-add-webdav.png)

- **Nextcloud** asks the server's address (`https://cloud.example`, or one with the folder it is installed in; an
  address copied from the browser while in Nextcloud works too), the user name and an app password: **Continue**
  finds the account's files and connects at once, or says what is wrong (the name or password refused, no Nextcloud
  at that address). The connection shows the files of the whole account, or of the **folder** typed in the form.

![Adding a Nextcloud connection](../images/connections-add-nextcloud.png)

- **SFTP** asks the server (`nas.example`, with `:2222` when its port isn't 22, and `/folder` to connect to a folder
  of it rather than the account's home folder), the user name, and the password, or with **Name and key** the private
  key (pasted whole, from `-----BEGIN` to its `-----END` line; OpenSSH and PEM keys) and its passphrase if it has
  one. The first **Continue** sends nothing to the server but shows its key, such as `ssh-ed25519 SHA256:q4Tm…`:
  make sure it is the server's own (whoever runs it sees it with `ssh-keygen -lf` on its host key, or it is shown
  when connecting with `ssh`), then copy it into **Server's key** and **Continue** again. SFE keeps it with the
  connection: if the server later shows another key (reinstalled, or someone in between), the connection asks to be
  signed in to again, and the new key is shown to check.

![Adding an SFTP connection](../images/connections-add-sftp.png)

- **FTP** asks the server (`nas.example`, with `:2121` when its port isn't 21, `/folder` to connect to a folder of
  it rather than the account's home folder, and `ftps://` before it for a server securing its connections from the
  first byte, port 990), the user name and the password. When this computer doesn't trust the server's certificate,
  the first **Continue** sends nothing but shows its fingerprint, such as `SHA256:3F:A2:…`: make sure it is the
  server's own (whoever runs it sees it with `openssl x509 -noout -fingerprint -sha256 -in` its certificate file, or
  in the NAS's settings), then copy it into **Server's certificate** and **Continue** again. SFE keeps it: if the
  server later shows another one this computer doesn't trust either, the connection asks to be signed in to again.
  Tick **Plain FTP** only for a server without TLS on a network you trust.

![Adding an FTP connection](../images/connections-add-ftp.png)

- **S3-compatible storage** asks the address of the service (`https://s3.eu-west-3.amazonaws.com`, see the table
  [above](#s3-compatible-storage)), the region, the bucket, the access key ID and the secret access key. When you
  click **Continue**, SFE lists the bucket with that key and connects at once, or says what to change: the key was
  refused, there is no bucket of that name, or the bucket is in another region. Type a **folder** in the form to
  show only that folder of the bucket. SFE keeps the secret access key with the connection, protected by the server's
  keys, and never shows it again. It never sends the secret to the service: each request is signed with it.

![Adding an S3-compatible connection](../images/connections-add-s3.png)

A sign-in lasts 10 minutes and works once, for the account that started it.

**Step by step** next to the add buttons opens the [Add a connection wizard](wizards.md#add-a-connection), which also
gives the connection to the space's groups before the sign-in.

## Managing a connection

**Manage** opens what you may do with it:

- **Rename**, **Read only** (nothing is changed in the storage through SFE, whatever the groups allow), **Off** (kept,
  with who uses it, but nobody opens it).
- **Sign in again** when it shows **Sign in again** in red: Dropbox no longer accepts its sign-in (access removed at
  Dropbox, or the server's keys lost with a restored backup). It stays the same connection, with the same people;
  signing in to another Dropbox account than before is said, as people then see other files. Until then, opening the
  connection says **This connection needs signing in again**, with a link here for those who can; the others are
  told to ask whoever manages it.
- **Who uses it** (space and server connections): **Groups of this space** — **Doesn't see it**, **Reads it** or
  **Reads and changes it**; for a server connection, the **spaces it is offered to** (every space, or some), then each space's
  administrators choose their groups.
- **Folder rules…** (space and server connections, for those who manage the space's connections): see below.
- **Index in this space**: where the space's index of the connection stands (files and folders, when it was last
  synced, a first listing still under way, what stopped the last sync), and **Sync now**. See below.
- **Remove**: the connection goes with who used it and its folder rules; the files stay in the storage.

![Managing a space connection: its index and the groups using it](../images/connection-manage.png)

### The index of a connection

Each space keeps an index of the connections opened in it: the names, sizes and dates the storage tells (nothing is
downloaded for it). Listings, searches and tags use it (below).

- It begins the first time someone opens the connection in the space, and is brought up to date again when the
  connection is opened and its index is more than 10 minutes old. While someone views one of its folders, what
  changed in Dropbox or Google Drive is read every 30 seconds or so (not a run of the task below).
- The first sync lists every folder, one after the other: Dropbox answers about three folders a second, and 500 files
  of one folder in about half a second, so a million files in ten thousand folders take about an hour. It goes on
  where it stopped after a restart. Later syncs only read what changed since (Dropbox and Google Drive tell it; a
  folder moved into a Google Drive connection from elsewhere is listed then). A Nextcloud, WebDAV, SFTP or FTP server and an S3-compatible storage tell no
  changes: each sync lists every folder again, and a folder open in SFE shows what was changed elsewhere when it is listed again.
- What you change through SFE (new folders, uploads, renames, moves, deletes, copies with the library) is in the
  index at once. A folder copied inside the connection gets its contents at the next sync.
- If the storage forgets where the index was (Dropbox after a long pause, for example; Google Drive when a shared
  drive is added, removed or renamed for a connection showing them all), the next sync lists everything again;
  renamed files keep their place in the index.
- Paths longer than 260 characters are left out of the index, and counted in its status.
- **Sync now** (in **Manage**, for those who manage the connection) syncs it at once in the background. Every sync
  is a run of the **Connection index** task of [Background tasks](background-tasks.md): its history and log, and
  schedules that sync every connection indexed in the space. A connection of someone's own account is not named in
  the space's history, and only its owner sees where its index stands.
- Removing a connection, or no longer offering a server connection to a space, removes its index there.

### Folder rules of a connection

Like [folder access](spaces-and-accounts.md#folder-access) in the library, a space can narrow what its groups and
accounts may do in some folders of a space or server connection: **Manage** › **Folder rules…** opens the same card.

- **New rule**: pick a folder of the connection (every folder is listed, whatever rules apply to you), then a group
  or an account of the space and a level: **Hidden**, **Read only** or **Read & write**. Each rule's level can be
  changed later, or **Inherit (remove)** to remove it.
- The nearest rule above a folder decides, and groups add up, as in the library. A group still needs its level under
  **Groups of this space** to see the connection at all; a rule never opens it to a group without one, and a
  connection made **Read only** stays read only.
- Each space sets its own rules in a server connection; a space no longer offered the connection loses them. An
  account's own connection has none.
- A space has at most 250 rules per connection. The card has no **Who has access** report for a connection.
- Renaming or moving a folder of the connection here takes its rules along, for every space. When a move would let
  more of your space's people see or change the folder (it goes under a folder they see more of), you are asked
  first, as for a move in the library, and can **Keep the access they have now**; the other spaces' rules simply
  follow. A folder moved out of the connection (into the library, or another connection) takes its rules away; a
  deleted folder keeps them, shown as not found, to re-point if it comes back.
- A rule remembers its folder's id at Dropbox: a folder renamed or moved at Dropbox itself keeps at least that rule's
  restrictions where its listing shows it, and when opened (its subfolders follow the place it is in now). The card
  still shows the rule at the old place: re-point it there.

![The folder rules card of a connection](../images/connection-folder-rules.png)

## Browsing a connection

The connections you may use are listed in the sidebar under **Connections**, under the quick links. One opens its files
in the usual listing: folders first, sorted as you choose, pictures and videos shown with their thumbnails.

![A Dropbox folder in SFE](../images/connection-listing.png)

- Pictures, videos, audio, PDF files, text files and the text formats (Markdown, JSON, CSV, subtitles) open in the
  viewer ([previews](#previews-of-a-connections-files)). A search typed there searches the connection
  ([below](#searching-a-connection)); files show their tags ([below](#tags-on-a-connections-files)).
- **Download** saves a file; several, or a folder, come as one zip, written while it downloads (as in the library;
  what has no content, a Dropbox Paper document, is listed in `SFE - left out.txt` inside).
- **Google Drive** shows **My Drive** and **Shared drives** (each shared drive the account sees) at its top: a
  connection's folder can be one of them (`My Drive/Photos`). Google Drive lets a folder hold several items of one
  name, and a name hold a `/`: such an item shows the start of its id in its name, before the extension
  (`Report [~1aB3cD].pdf`), so each one opens apart; a `/` shows as `∕`. Google's own documents (Docs, Sheets,
  Slides…) are listed but can't be opened or downloaded yet. A folder renamed or moved in Google Drive itself may
  still open at its old path for up to two minutes. What SFE writes there never takes a name already in the folder:
  a name taken asks keep both, replace or skip, as elsewhere. My Drive and the shared drives themselves can't be
  renamed, moved or deleted from SFE, only what is in them.
- Once the space's [index](#the-index-of-a-connection) holds a folder whole, the folder is listed from it, without
  asking Dropbox: at once, sorted whatever its size, and what you change through SFE shows at once; what was changed
  in Dropbox itself (its website, its app, another computer) shows in the folder you are viewing within about 30
  seconds, unless you switched off **Show changes made outside SFE**
  ([seeing changes](../user-guide/managing-files.md#seeing-changes-made-elsewhere)); elsewhere, after the next sync. Names sort
  as in the library (`file2` before `file10`).
- Until then (the first sync still under way, or the index not synced for more than 30 minutes), the folder is read
  from Dropbox, and items not in the index yet are faded, as files not scanned are in the library. A folder of more
  than 20,000 items read from Dropbox is listed in its order, the sort off.
- **Properties** (item menu) shows a file's or folder's size, date (Dropbox keeps none for folders), path and
  Dropbox's content hash; on your own connection, the Dropbox account too; and its **Access** section, as in the
  library: what you may do with it and why not, the folder whose rule decides, and under **Dropbox** whether
  Dropbox takes changes where it is.
- A folder you can't change shows the **Read only** chip, as in the library
  ([read-only folders](../user-guide/browsing.md#read-only-folders-and-files)): the connection made read only, its
  groups given **Read only**, a folder rule, or the provider itself refusing changes (a folder shared with the
  account to view only, in Dropbox, Google Drive or Nextcloud). Such shared folders, and what is in them, also get a
  small lock in a listing read from the provider.
- Where the connection gives you **reads and changes**: **New folder**, **Rename** (F2) and batch rename, **Delete**
  (into Dropbox's deleted files, Google Drive's trash or Nextcloud's deleted files, where they are kept for a while, as
  the delete dialog says: no Undo in SFE; restore them at the provider; on a WebDAV, SFTP or FTP server or an S3-compatible storage **for good**: the dialog
  says it can't be undone; a bucket that keeps versions keeps the old ones at the service),
  and moving or copying inside the connection by cut and paste
  (Ctrl+X / Ctrl+C, Ctrl+V) or by dragging onto a folder. A connection made read only shows none of them. Google
  Drive copies files only: a folder copied there is made again and its files copied one by one, which takes a while
  for a large folder. An SFTP or FTP server can't copy: a copy inside such a connection is done by SFE, which reads each
  file and writes it again, as between two places (it shows in the operations panel, with its progress, a question
  when a name is taken, and Retry for what failed). A copy into the folder it is in keeps both (a number is added to
  its name); a folder can't be copied into itself.
- **Upload** files or folders (the button, or dropping them from the desktop) on such a connection: each part goes
  on to the provider as it arrives, nothing is kept on the server. A Nextcloud or WebDAV server takes a file in one
  piece: the parts wait in a file on the server running SFE (its free space is checked first) and are sent once the last one
  is there. An S3-compatible storage works the same way, except that a file of 64 MB or more is then sent in parts
  of 16 MB or more (up to 5 TB in all), so a part that fails is sent again on its own. An SFTP or FTP server takes each part as it arrives, into `name.1a2b3c4d.sfe-partial` in its folder, renamed
  once the last one is there. In Google Drive, a file being uploaded appears
  once its last part is sent as `name.1a2b3c4d.sfe-partial` in its folder, and takes its name when the upload
  finishes; one left so (the upload given up at the very end) can be deleted. As in the library, a name already taken asks keep both,
  replace or skip, and the space's largest file size applies. An upload into a connection interrupted by reloading
  or closing the page, or by a restart of the server, goes on as in the library: the operations panel lists it when
  you come back, and picking or dropping the same file into the same folder sends the rest. Unfinished uploads into a
  connection are dropped after 24 hours without a piece, or when the connection is removed.
- When Dropbox no longer accepts the connection's sign-in, the listing says so and the connection shows **Sign in
  again** for whoever manages it. When Dropbox asks to wait (too many requests), wait a moment and try again.

## Previews of a connection's files

- **Thumbnails** come from Dropbox (asked 25 at a time), Google Drive (one by one; pictures, videos, PDFs and
  Google's own documents) or Nextcloud (one by one; the files it makes previews of: pictures, and the others its
  administrator turned previews on for) and are kept on the server, so a folder seen again shows them at once without asking the
  storage; a file changed there gets a new one. Pictures Dropbox doesn't thumbnail (photos
  over 20 MB, formats it doesn't know) are made by the server from the file itself, when the server has ffmpeg.
  A WebDAV, SFTP or FTP server or an S3-compatible storage makes none: the server running SFE makes pictures' thumbnails from the files (downloaded into its
  cache, with ffmpeg), and a video's once it has been played.
- **Videos** the browser plays are played straight from Dropbox, seeking as usual. Others (HEVC, AVI, MKV…) are
  converted by the server, as in the library, when the space converts videos
  ([Playback](playback.md)): the server first downloads the whole file into its cache, so the first play of a large
  video waits for that download; files over the cache's largest file size are not converted.
- **Text files** (and Open as text), Markdown, JSON, CSV and subtitles open read only, up to 10 MB: no editing, no
  Follow, no parts of larger files. EPUB books, Flash movies and archives don't open in the viewer there: download
  them. Pictures and text can't be saved back to a connection from the editors.
- **Width, height and duration** of a file are learnt when it passes through the server: a thumbnail from Dropbox
  or Google Drive that tells them, or a file downloaded for a preview. They then show in the listing and `w:`, `h:`, `r:`, `d:`
  find the file. Nothing downloads everything to learn them.
- **The cache** (Administration › Settings › Connections, server administrators): one for the whole server, under
  the thumbnail cache folder (`connections`): its size (4096 MB; 0 turns previews made by the server off), the
  largest file downloaded (2048 MB) and how long unused files stay (30 days). Removing a connection removes its
  cache. Each person downloads only a couple of files into it at once ("try again in a moment" otherwise).

## Searching a connection

The search box searches the connection you are browsing, from the space's [index](#the-index-of-a-connection) of it:
the folder you are in and below, with the library's [query language](../user-guide/search.md#the-query-language),
sorts and count. Dropbox is not asked: results come at once, even while Dropbox asks to wait.

![A search in a Dropbox folder](../images/connection-search.png)

- What is found is what the index holds. Until its first sync ends (or while it lists everything again, or when it
  hasn't been synced for more than 30 minutes) the results say they may be incomplete; a connection never opened in
  the space isn't indexed yet: searching it starts its index.
- Dropbox doesn't tell the width, height or duration of files when listing them: `w:`, `h:`, `r:` and `d:` find
  only files whose [previews](#previews-of-a-connections-files) told them, and the **Duration** and **Resolution**
  sorts list the others by path.
- Names sort as in the connection's folders (`file2` before `file10`).
- Folder rules apply: files of folders hidden from you are in no result and no count.
- **Everywhere** (the chip at the end of the search box) searches the library and each connection you use, the
  results grouped by place ([Search › Everywhere](../user-guide/search.md#everywhere)).

## Tags on a connection's files

A connection's files take the space's tags as the library's do, with the same dialogs: **Tags…** of a file or of the
selection, the tag button of a folder or of a search, a tag's menu on a file. The tags are kept in the space's
[index](#the-index-of-a-connection) of the connection, never in Dropbox: Dropbox and other spaces don't see them.

![The tags of every file of a Dropbox folder](../images/connection-folder-tags.png)

- The same rights as in the library (**See tags**, **Tag files**), where the connection's folder rules let you: files
  of folders hidden from you can't be tagged and their tags aren't shown. A folder you only read can be tagged:
  tagging changes nothing in Dropbox.
- Tags follow a file renamed or moved, in SFE or in Dropbox itself (the index knows it by Dropbox's id), and survive
  Dropbox forgetting where the index was.
- A whole folder, or every result of a search, counts and changes the files the index holds. A file Dropbox has and
  the index doesn't yet (added in Dropbox since the last sync) is asked of Dropbox when you tag it alone or in a
  selection; in a folder's or a search's tags, it is not counted or changed until the next sync brings it.
- A connection never opened in the space isn't indexed yet: tagging its files waits until its first sync has run.
- Tag counts (the tag list, the sidebar, a tag's editor) count the **library's** files only, so they never tell
  about a connection's files, a connection of someone else's account included; a folder's or a search's tags count
  the connection's files you see.
- Deleting a tag removes it from the connections' files too.
- A connection of someone's own account keeps its tags for its owner only.

## Between the library and a connection

Copy or move files and folders between the library and a connection like between two folders: **cut and paste**
(Ctrl+X / Ctrl+C, then Ctrl+V in the other place), **drag** them onto a folder or onto a connection in the sidebar, or
**Move to… / Copy to…**, whose folder picker starts with **Places**: the library and the connections you may change.

- It runs as a job of the operations panel (progress, cancel, the same keep both / replace / skip question).
- Each part goes on as it is read: the server keeps no copy. Sizes, and Dropbox's content hash, are checked; a moved
  file leaves its place only once its copy is checked, into SFE's trash (library) or Dropbox's deleted files.
- Files keep their tags, moved or copied either way (a moved file's source loses them). Files arriving in the library
  also get the folder's default tags. A connection never opened in the space starts being indexed by the transfer;
  files arriving before its first sync has begun come without their tags.
- From a connection you only read, files can be copied into the library, never pasted into it.
- When some items failed (Dropbox unreachable, a file larger than the space allows, a name refused), **Retry** in the
  operations panel starts them again, for a day after the transfer ended. A file the failed transfer already wrote is
  taken as done when a copy finds it the same size; a move asks instead unless its content is proven the same.
- Each transfer is a run of **Administration › Tasks › History**, with a line per item.

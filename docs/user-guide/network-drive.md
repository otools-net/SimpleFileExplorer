# Network drive (WebDAV)

SFE can show a space's files as a network drive. Windows Explorer, macOS Finder, the file managers of Linux and many
phone apps can then open the files, copy them in and out, and change them, as if they were on a disk of their own.
They use WebDAV, a standard way to reach files over the web. The same rights, folder rules, trash and previous
versions apply as in the browser.

To use the network drive, you need three things:

1. An administrator turns the network drive on in the space, and gives you the right to use it.
2. You make an access token for the device. The token is the password of the network drive.
3. You connect the device to the address of the space, with your user name and the token.

## Which apps have been tried with SFE

Only some of the apps on this page have been tried against SFE. The steps for the other apps follow what their makers
publish, so the names of menus and buttons can be different in your version of the app.

| App | Tried with SFE? |
|---|---|
| rclone | Yes. SFE's own checks list, copy, change, rename and delete files with it. |
| davfs2 (Linux) | Yes, version 1.7.3. SFE's own checks mount it and use it, including its locks. |
| Windows Explorer and `net use` | Not yet. SFE follows how Windows behaves, as Microsoft describes it. |
| Microsoft Office | Not yet. SFE follows the locks that Office asks for, as Microsoft describes them. |
| macOS Finder | Not yet. |
| GNOME Files and Dolphin (Linux) | Not yet. |
| Infuse, VLC and nPlayer | Not yet. |
| KOReader | Not yet. |
| FolderSync and PhotoSync | Not yet. |

If an app on this page doesn't work as described, tell the people who run your SFE server, or report it to
the SFE project.

## Turn on the network drive (administrators)

The network drive is off in every space until an administrator turns it on.

![Administration › File management › Settings, the Network drive group](../images/admin-files-network-drive.png)

1. Open **Administration › File management › Settings**.
2. Tick **Open the space as a network drive (WebDAV)**, then click **Save**.
3. Check that access tokens are allowed. Server administrators find this setting under **Administration › Spaces &
   accounts › Token settings**. Access tokens are allowed unless someone turned them off.
4. Give the right to the people who will use the network drive. By default, only the Administrators group has the
   right **Use the space as a network drive** (`files.webdav`) and the right to make access tokens
   (`account.tokens`). To let other accounts use the network drive, open **Administration › Spaces & accounts ›
   Groups** and give both rights to their group.

Folder rules apply on the network drive as they do in the browser: a hidden folder stays hidden, and a read-only
folder can't be changed. The space's other settings apply too. For example, the largest file to upload is the same
for both. If your home folder has a [storage limit](browsing.md#storage-limit), a file that doesn't fit is refused,
and the free space that the device shows for your home folder is the room that the limit leaves.

The same group of settings has two more settings:

- **macOS Finder's own files** decides what SFE should do with the files that Finder writes beside each file
  (`._name`) and in each folder (`.DS_Store`). See [macOS Finder](#macos-finder).
- **Longest lock (minutes)** is a setting of the server. See [Locks](#locks).

If people reach SFE from the internet, use https only: the network drive sends the token with every request, and
over plain http anyone on the way can read it. The [exposure check](../administration/README.md#exposure-check)
warns when the network drive is on and SFE doesn't require https. A reverse proxy in front of SFE needs a few lines
for the network drive: see [Putting SFE on the internet](../administration/internet.md#the-network-drive-webdav).

## Make an access token for your device

![A new token for a network drive, with its address and user name](../images/token-network-drive.png)

1. Open **⋮ › My account › Access tokens** and click **New token**.
2. Give the token the name of the device, for example “Laptop” or “Ann's phone”.
3. In **What it is for**, choose **A network drive (WebDAV) that only reads**, or **A network drive (WebDAV) that
   reads and changes files**. SFE then chooses the rights that the network drive needs, and the space that you are
   browsing.
4. Click **Create**.
5. Copy the token now, because SFE never shows it again. Under the token, SFE shows the address of the network drive
   and your user name.

Make one token for each device. If you lose a device, you can then revoke its token alone, and the other devices go
on working. Your own password never works on the network drive, and the second step at sign-in is never asked there.
A token acts as your account: if you lose a right, or an administrator disables your account, the network drive
stops at once. More about tokens: [Access tokens](../administration/my-account.md#access-tokens).

## The address

The address of a space is `/dav/` followed by the space's short name, after the address of SFE. If you open SFE at
`https://files.example.com/`, and your space's short name is `family`, the address of the network drive is:

```
https://files.example.com/dav/family/
```

The token sheet shows this address when you make the token, so you don't need to find the short name yourself. The
address `https://files.example.com/dav/` lists every space that your token reaches, as folders.

In every app, the user name is your sign-in name, and the password is the token.

## Windows

Windows Explorer connects to a network drive only over https. With plain http, Windows doesn't send the user name and
the password at all, so the connection fails.

To connect in Explorer:

1. Open **This PC**, then choose **Map network drive** in the **⋯** menu (or in the **Computer** tab).
2. In **Folder**, type the address, for example `https://files.example.com/dav/family/`.
3. Tick **Connect using different credentials**, then click **Finish**.
4. Type your user name, and paste the token as the password.

You can also connect in a command prompt. This command connects the drive letter `Z:`:

```
net use Z: https://files.example.com/dav/family/ /user:ann sfe_… /persistent:yes
```

Windows has two limits of its own, which SFE can't change:

- **Files larger than 50 MB:** by default, Windows refuses to copy a file larger than about 50 MB from a network
  drive. Windows shows an error that the file size exceeds the limit allowed.
- **Large folders:** Windows refuses to show a folder when SFE's answer about it is larger than 1 MB. That happens
  with folders of a few thousand items, and sooner when the names are long. Windows then shows the folder as empty,
  or shows an error.

To raise both limits, an administrator of the Windows computer changes two values in the registry, then restarts the
WebClient service:

1. Open the Registry Editor (`regedit`) and go to
   `HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\WebClient\Parameters`.
2. Set `FileSizeLimitInBytes` to `4294967295`. That is 4 GB, the largest value that Windows accepts.
3. Set `FileAttributesLimitInBytes` to a larger value, for example `10000000` (10 MB), which allows folders ten
   times larger.
4. Restart the WebClient service. In a command prompt that runs as administrator, type `net stop webclient`, then
   `net start webclient`.

Files larger than 4 GB can't be copied through Explorer at all. Copy them in the browser, or with
[rclone](#rclone).

The value `BasicAuthLevel`, in the same place of the registry, decides whether Windows should send the password over
plain http. Its default, `1`, allows https only. Change it to `2` only for an SFE on your own computer or your own
home network. Even then, anyone on that network can read the token.

Microsoft Office and Explorer lock a file before they save it. See [Locks](#locks).

## macOS Finder

1. In Finder, choose **Go › Connect to Server** (⌘K).
2. Type the address, for example `https://files.example.com/dav/family/`, then click **Connect**.
3. Choose **Registered User**, type your user name, and paste the token as the password.

The space then appears in Finder's sidebar under **Locations**. You can read and change the files.

Finder writes files of its own beside your files: a `._name` file beside each file, and a `.DS_Store` file in each
folder. By default, SFE throws them away: Finder is told that they were saved, but they never reach the library, so
other apps and people don't see them. Finder tags and other Finder details of your files are lost then. An
administrator can choose to keep them, with the setting **macOS Finder's own files**. SFE then saves them like any
other file.

## Linux

**GNOME Files** (Nautilus) and other file managers of GNOME: open **Other Locations**, type the address in **Connect
to Server**, and write `davs://` in place of `https://`:

```
davs://files.example.com/dav/family/
```

Then type your user name and the token. In KDE's **Dolphin**, the address starts with `webdavs://` instead.

**davfs2** mounts the space as a folder of the system, for every program. Put the user name and the token in
`/etc/davfs2/secrets` (or `~/.davfs2/secrets` for your own mounts), on one line:

```
https://files.example.com/dav/family/ ann sfe_…
```

Then mount it, for example in `/mnt/sfe`:

```
sudo mount -t davfs https://files.example.com/dav/family/ /mnt/sfe
```

davfs2 keeps a copy of each file that it opens, and sends the changes when the file is closed. It locks each file
while it writes it (see [Locks](#locks)).

## rclone

rclone copies and syncs files between a computer and the network drive, on Windows, macOS and Linux. It also copies
files larger than 4 GB, which Windows Explorer can't. Make a remote of the type `webdav`:

```
rclone config create sfe webdav url https://files.example.com/dav/family/ vendor other user ann pass sfe_… --obscure
```

Then, for example, `rclone copy Pictures sfe:Pictures` copies a folder of the computer to the space. With
`vendor owncloud` in place of `vendor other`, rclone also sends the date of each file, and SFE keeps it.

## Infuse, VLC and nPlayer

These players play videos and music from the network drive. They read only the part of the file that they play, so
a long film starts at once, and you can jump in it.

- **Infuse** (iPhone, iPad, Apple TV, Mac): choose **Add Files**, then **Add Share**, and choose **WebDAV**. Type the
  address of SFE in the address field, and `/dav/family/` as the path if Infuse asks for one. Type your user name and
  the token, and choose https if SFE is on the internet.
- **nPlayer** (iPhone, iPad, Android): add a server of the type **WebDAV**, with the address, your user name and the
  token.
- **VLC**: if your version of VLC offers WebDAV among its network servers, add one with the address, your user name
  and the token. Otherwise, VLC can still play one file: open the address of the file, for example
  `https://files.example.com/dav/family/Videos/Holiday.mp4`, as a network stream (on a computer, **Media › Open
  Network Stream**). VLC then asks for your user name and the token.

A token that only reads is enough for these players.

## KOReader

KOReader is an app for e-readers. It can download books from the network drive, and upload its reading statistics
there.

1. Open the file browser's **Cloud storage**, and add a new **WebDAV** account.
2. In **Server address**, type the address, for example `https://files.example.com/dav/family/`. You can add a
   folder at the end, for example `https://files.example.com/dav/family/Books/`.
3. Type your user name, and the token as the password.

KOReader needs a token that changes files if it uploads anything. Otherwise, a token that only reads is enough.

## FolderSync and PhotoSync

FolderSync (Android) and PhotoSync (Android, iPhone) copy files from a phone to the network drive, for example to
back up the camera. [Backing up a phone](phone-backup.md) shows how to set them up.

## Locks

Some apps lock a file while they change it, so that other apps on the network drive can't change it at the same
time. Microsoft Office locks a document while it is open, and Windows Explorer and davfs2 lock a file before they
save it. Finder and other apps lock files too.

- A lock ends when the app removes it. If the app stops without removing its lock, the lock ends by itself after
  **Longest lock (minutes)**, which is 60 minutes by default. An app that keeps a file open renews its lock before
  that time.
- Locks only stop other apps on the network drive. They don't stop changes made in the browser.
- When the server restarts, every lock ends. The apps lock the file again when they next save it.
- Only the account that took a lock can remove it. Even an administrator can't remove another account's lock. If an
  app on another device of yours holds a lock, close the file there, or wait until the lock ends.

## What to expect

- **Deleting** an item on the network drive moves it to the [trash](managing-files.md), as in the browser. If the
  space deletes for good, the item is gone at once.
- **Saving over a file** keeps what the file was before as a previous version in the trash. If an app saves the same
  file many times in a row, SFE keeps one previous version for each 15 minutes, so the trash doesn't fill up with
  versions. Tags, ratings and favourites of the file stay.
- **Moving and copying** on the network drive works as in the browser. If an app stops waiting for a long move or
  copy, SFE finishes it anyway, and the move or copy shows in your operations panel in the browser.
- **Hidden items**, such as names that start with a dot, are always listed on the network drive, even when the
  browser hides them. Sync apps need to see the files that they wrote. Folder rules still hide what you may not see.
- **The browser shows changes at once.** Files that you add on the network drive are indexed at once, and open
  browser tabs show them.
- **During a scan**, a change can wait up to 30 seconds. If the scan takes longer, SFE asks the app to try again in a
  minute. Most apps try again by themselves. Explorer shows an error, and you can copy again.
- There is **no undo** in the browser for changes made on the network drive. The trash and the previous versions are
  the way back.
- A network drive can upload **four files at once** for each account. More uploads wait their turn.

## When it doesn't work

- **The address answers “not found”:** check that the network drive is on in the space, and that the short name in
  the address is right. A token made for one space reaches only that space.
- **The app keeps asking for the password:** check that the user name is your sign-in name, and that the password is
  the token, not your own password. Check that the token isn't revoked or expired.
- **The address answers “forbidden”:** your account doesn't have the right **Use the space as a network drive** in
  this space. Ask an administrator.
- **Windows doesn't connect, or doesn't ask for a password:** Windows needs https. Check also that the WebClient
  service is running.
- **On a server that runs in Local mode**, only the computer that runs SFE can use the network drive, and only with
  an administrator's token.

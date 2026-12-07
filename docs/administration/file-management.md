# File management

**Administration › Library › File management**: the trash of the space, the uploads under way and the settings of
[managing files](../user-guide/managing-files.md).

## Trash

What was deleted to the trash, newest first, with its size, when and by whom: **Restore** puts an item back where it
was, **Delete** deletes it for good, **Empty the trash** deletes everything you may for good. Rights: `files.delete`
(see and restore what you deleted, and what was deleted where you may delete), `files.deletePermanently` (delete for
good). A file saved over in the [text editor](../user-guide/editing-text.md) leaves its previous version here, marked
**previous version**: restored, it comes back next to the file, with a number added to its name. A folder that had folder access rules of its own shows only to whoever deleted it and to those who manage the
space's access. Server administrators see everything. A right click on an item opens its menu: Restore, Delete
for good, and the folder it was deleted from (also in a new tab).

Those who see the whole trash (server administrators, and those who manage the space's accounts when no folder rule
limits them) read at the top what it holds in all ("The trash holds 12 GB."), from the sizes the index knew when the
items were deleted; items deleted before they were indexed are counted apart.

![Administration › File management › Trash](../images/admin-files-trash.png)

## Uploads

Everyone's unfinished uploads in the space (right `settings.files`): the file, who sends it, how much arrived and when
the last piece came. **Cancel** stops one and removes what it received (also in its right-click menu, with the folder
it goes into). Each person sees their own in the page's
panel; uploads that receive nothing for **Keep unfinished uploads for** are removed by themselves (checked every 10
minutes, and when the server starts).

![Administration › File management › Uploads](../images/admin-files-uploads.png)

## Settings

Right: `settings.files`.

![Administration › File management › Settings](../images/admin-files.png)

| Setting | Default | |
|---|---|---|
| **Always delete permanently** (`Sfe:Files:DeletePermanently`) | off | Every delete skips the trash: files are gone at once, and only those with `files.deletePermanently` can delete. What is already in the trash stays (restore and purge still work) |
| **Days in the trash** (`Sfe:Files:Trash:RetentionDays`) | 30 | Then the **Trash purge** task deletes it for good (it also runs by itself when the trash is used); 0 keeps everything until the trash is emptied |
| **Keep the activity** (`Sfe:Files:Activity:Enabled`) | on | SFE keeps the [activity](../user-guide/activity.md) of the space: what is added, moved, renamed, deleted and tagged. When it is off, SFE adds nothing to it, and the lines that it kept go away with age |
| **Days the activity is kept** (`Sfe:Files:Activity:RetentionDays`) | 90 | SFE removes the lines of the activity that are older than this, every hour. A space keeps 50,000 lines at most, whatever this says; 0 keeps the lines until there are 50,000 |
| **Free space kept by copies and uploads** (`Sfe:Files:MinimumFreeSpaceMegabytes`) | 1024 | A [copy](../user-guide/managing-files.md#move-and-copy) or an [upload](../user-guide/managing-files.md#upload) is refused when it would leave less free space than this (in MB) on the drive it goes to (behind a junction, a mounted folder or a link, the disk it leads to; for an upload, also the disk where its parts are kept until it ends); 0 lets them fill the drive |
| **Largest file to upload** (`Sfe:Files:Uploads:MaxFileSizeMegabytes`) | 0 | In MB; 0: no limit |
| **Keep unfinished uploads for** (`Sfe:Files:Uploads:KeepUnfinishedHours`) | 48 | Hours without a piece arriving before an unfinished upload is removed with what it received |
| **Largest zip to download** (`Sfe:Files:MaxArchiveMegabytes`) | 0 | In MB; a [zip of several files or a folder](../user-guide/managing-files.md#download-several-files-or-a-folder) larger than this, as the index counts it, is refused before it starts (folders not indexed count nothing); 0: no limit |
| **Only names Windows accepts** (`Sfe:Files:PortableNames`) | on | New names must also work on Windows: no `< > : " \ \| ? *`, no name ending with a dot or a space, no device names (`CON`, `NUL`, `COM1`…). Keep it on when the library is shared with Windows computers or may move to one. A Windows server always refuses them |
| **Where SFE keeps its work files** (`Sfe:Files:WorkFolder`) | On the server | **In the library** (`Library`): a hidden folder `.sfe` at the library's root. **On the server** (`Server`): the server's data folder, beside the thumbnails (`work`) |

### Network drive

The **Network drive** group turns on WebDAV for the space, so that Windows Explorer, macOS Finder and other apps can
open its files. [Network drive](../user-guide/network-drive.md) explains how to turn it on and how to connect each
computer and app.

![The Network drive group](../images/admin-files-network-drive.png)

| Setting | Default | |
|---|---|---|
| **Open the space as a network drive (WebDAV)** (`Sfe:WebDav:Enabled`) | off | When it is on, the accounts that have the right **Use the space as a network drive** can open the space at `/dav/` followed by its short name. They sign in with an access token, so access tokens must be allowed too |
| **macOS Finder's own files** (`Sfe:WebDav:MacMetadata`) | Throw them away | This decides what SFE should do with the `._name` and `.DS_Store` files that Finder writes. When SFE throws them away, Finder tags are lost |
| **Longest lock (minutes)** (`Sfe:WebDav:LockMinutes`) | 60 | A setting of the server. A lock that an app took ends after this time, unless the app renews it. It can be 1 to 1440 minutes |

## The work folder

File management keeps work files of its own: the trash, and uploads not finished yet (`uploads`).

- **On the server** (the default; in the server's data folder), the library holds nothing of SFE's, but when the data
  folder is on another drive, large files are copied from one drive to the other.
- **In the library**, they stay on the library's own drive, so putting a file in the trash is a rename, however large
  the file. The folder is hidden (Windows' hidden attribute; on Linux its dot hides it). Choose it for a library of
  large videos on a drive of its own.

Spaces created before 1.82, when the library was the default, keep their work files in the library
([upgrading](../upgrading.md#to-182)).

Either way, the name `.sfe` at the library's root is reserved: it is never listed (not even with hidden items shown),
scanned, searched or reachable from the web pages, and no file or folder can be given that name there.

Changing the setting doesn't move what is in the trash: each item stays (and is restored) from where it went. Who may
create folders and files, rename, move, copy, upload and delete is decided by the rights `files.createFolders`,
`files.createFiles`, `files.rename`, `files.move`, `files.copy`, `files.compress`, `files.extract`, `files.upload`, `files.delete` and
`files.deletePermanently`. The Administrators group of each space has them, and you can give them to other groups
([Spaces & accounts](spaces-and-accounts.md#groups)). [Folder access](spaces-and-accounts.md#folder-access) also
decides where these rights apply.
The server's account needs write access to the library ([Installation](../installation.md)).

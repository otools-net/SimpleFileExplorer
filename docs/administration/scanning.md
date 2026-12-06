# Scanning

**Administration › Scanning** sets what [scans](../user-guide/scanning.md) should leave out, which files are photos,
videos and audio, and what scans should read from the files. This page needs the right `settings.scanning`.

## What to scan

![Scanning › What to scan](../images/admin-scanning-skipped.png)

| Setting | |
|---|---|
| **Ignored folders** | Scans skip every folder that has one of these names, wherever the folder is. Write one name per line, for example `$RECYCLE.BIN` (`Sfe:Scan:IgnoredDirectories`) |
| **Ignored files** | Scans skip every file that has one of these names. Write one name per line, for example `Thumbs.db` (`Sfe:Scan:IgnoredFiles`) |
| **Excluded folders** | Scans leave out these folders of this space, and the folders inside them. Write each folder as a path from the top of the library, for example `Downloads` or `Movies/Old` (`Sfe:Scan:ExcludedFolders`). The index keeps what it already knows about these folders, but scans no longer update it. You can also add and remove folders with **Scans and previews…** in a folder's menu ([Excluded folders](../user-guide/scanning.md#excluded-folders)). **Remove from index…** with **Skip this folder in future scans** removes a folder from the index and adds it to this list |
| **Show hidden files and folders** | This setting is off by default, so hidden and system files (such as `Thumbs.db` and `desktop.ini`) are neither listed nor indexed. On Linux, a hidden file is a file whose name starts with `.` (`Sfe:ShowHiddenItems`) |

**Excluded folders** can be set only for a space, not at another level.

## Excluded folders

![Scanning › Excluded folders](../images/admin-scanning-exclusions.png)

This table shows every folder of the space that is kept out of scans, trickplay or thumbnail generation. It needs
the right `index.exclude`. The table holds the same lists as **Scans and previews…** in a folder's menu
([Excluded folders](../user-guide/scanning.md#excluded-folders)) and as the **Excluded folders** settings of Scanning,
[Thumbnails](thumbnails.md) and [Trickplay](trickplay.md#settings).

- Each list has a box. A change is saved as soon as you tick or clear the box. **Remove** takes the folder off every
  list.
- **Add folder…** lets you pick a folder of the library by clicking through the folders, and then choose what to keep
  it out of.
- A folder that was renamed or deleted outside SFE shows **folder not found**. You can only remove it.
- Folders that [folder access](spaces-and-accounts.md#folder-access) hides from you are not listed.

## File types

![Scanning › File types](../images/admin-scanning-fileTypes.png)

**Photos**, **Videos** and **Audio** hold the extensions of each kind of file (`Sfe:FileTypes:Images`, `Videos`,
`Audio`). The extensions decide how a file is previewed and opened, which files get thumbnails and trickplay, and
which files `r:hr` / `r:lr` consider. Other files are listed and searched as plain files. HEIC photos and camera RAW
files are photos by default: SFE shows them through a JPEG that it makes ([Picture formats](../user-guide/picture-formats.md)).

**More text files** holds the extensions that open as [text](../user-guide/text-files.md) in the viewer, in addition
to the extensions that the viewer already knows (`.txt`, `.log`, `.md`, `.json`, code and scripts…). For example, add
`out` or `dat` for files that your programs write. You can't add a media extension here (`Sfe:FileTypes:Text`).

## Indexing

![Scanning › Indexing](../images/admin-scanning-indexing.png)

| Setting | Default | |
|---|---|---|
| **Fingerprint files** | on | Reads a fingerprint of each file (its first and last megabyte), which is used to find [duplicates](duplicates-and-moves.md) and [moved files](duplicates-and-moves.md#moved-files) (`Sfe:Scan:ComputeHashes`) |
| **Read resolutions and durations** | on | Photos are read from their first bytes (JPEG, PNG, GIF, BMP and WebP), and HEIC and RAW photos from their headers. Other formats are read through ffmpeg. Videos and audio are read through ffmpeg (`Sfe:Scan:ReadResolution`) |
| **Index folders as they are opened** | on | When someone opens a folder, SFE indexes that folder in the background, at most once every 10 minutes. The folders inside it are not indexed. See below (`Sfe:Scan:IndexWhenListed`) |
| **Folders scanned at once** | 4 | This is a setting of the server (`Sfe:Scan:Parallelism`) |

Reading durations makes the first scan of many videos or songs slower. The next scan reads the files that were
indexed before the setting was turned on. Without ffmpeg, videos and audio are read once ffmpeg is set up.

### Folders indexed as they are opened

When **Index folders as they are opened** is on, opening a folder is enough: the folder's new files get their tags,
resolutions and durations, and searches find them. The server indexes the folder in the background, so the listing
never waits for it. The open listings refresh when the index has changed.

Files that are gone from the folder leave the index in the same way as after a scan: files with tags are kept as
[moved files](duplicates-and-moves.md#moved-files). SFE indexes a folder in this way at most once every 10 minutes.
It never does so while a scan or a file operation is working in the folder, and never in
[excluded folders](#excluded-folders). The folders inside the folder, and finding moved files again, are left to
scans.

A folder that was taken out of the index with **Remove from index…** comes back the next time someone opens it,
unless it is also excluded from scans.

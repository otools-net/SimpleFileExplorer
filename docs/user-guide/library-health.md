# Library health

The **Library health** page helps you find the files that often need tidying: temporary files, empty files, files
that can't be read, and the files that take the most space. Open it with **Library health** in the ⋮ menu.

![The Library health page](../images/library-health.png)

## What the page shows

Each line of the page is a ready-made search of the whole library. The number next to it says how many files the
search finds. SFE counts up to 10,000 files, and shows "10,000+" when a search finds more. The page counts when you
open it, one search after the other, so the numbers can take a few seconds to appear.

| Search | What it finds |
|---|---|
| **Temporary and junk files** (`health:temp`) | Files that programs and systems leave behind: `.tmp` and `.temp` files, downloads that never finished (`.crdownload`, `.part`), the lock files of Microsoft Office (`~$…`) and LibreOffice (`.~lock.…`), and the files that Windows and macOS write in folders (`Thumbs.db`, `desktop.ini`, `.DS_Store`, and the `._` files). |
| **Empty files** (`s:=0`) | Files of 0 bytes. |
| **Media that can't be read** (`health:broken`) | Photos whose size a scan couldn't read, and videos and audio files whose length a scan couldn't read. They may be damaged, or only partly copied. |
| **Content that doesn't match the extension** (`health:badext`) | Files whose first bytes aren't what their extension says, for example a picture named `.mp4`, or a web page named `.jpg`. |
| **Names that other systems refuse** (`health:name`) | Names that Windows or other systems can't store: names with `< > : " \ \| ? *` or a control character in them, names that end with a dot or a space, device names such as `CON` or `NUL.txt`, and names longer than 255 characters or bytes. |
| **Biggest files** (`s:>=1gb`) | Files of 1 GB or more. They open sorted by size, the biggest first. |

The page also links to [Duplicates & moves](../administration/duplicates-and-moves.md) when your account can see the
duplicates.

## Tidying up

Click a line to open its search in the listing. There you can work with the files as with any other search
([Search › Results](search.md#results)):

- To delete files, select them, then press the <kbd>Delete</kbd> key or click **Delete** in the selection bar
  ([Delete](managing-files.md#delete)). The files go to the [trash](managing-files.md#the-trash), so you can restore
  them if you change your mind.
- To fix a name or an extension, rename the file with **F2** or **Rename…** in its menu.

Look at what a search found before you delete it. Some programs need their empty files or their settings files,
such as `desktop.ini`.

## How the numbers are made

- The searches read the index, so they only know the files that a scan has indexed. A
  [scan](scanning.md) brings the numbers up to date.
- By default, scans skip hidden files and the files named `Thumbs.db` and `desktop.ini`
  ([Administration › Scanning › What to scan](../administration/scanning.md#what-to-scan)). So
  **Temporary and junk files** finds `Thumbs.db`, `desktop.ini`, `.DS_Store` and the `._` files only if you change
  these settings. On Linux, every file whose name starts with a dot is hidden.
- **Content that doesn't match the extension** and **Names that other systems refuse** come from checks that scans
  make. A scan reads the first bytes of each file when it makes the file's fingerprint, and checks them then. A file
  that no scan has checked yet is never counted. After an upgrade to SFE 2.1, each file gets these checks at its next
  scan ([Upgrading](../upgrading.md)).
- The content check only looks at pictures, videos and audio files whose format it knows: JPEG, PNG, GIF, BMP, TIFF,
  WebP, AVIF and HEIC pictures, MP4, M4V, MOV, 3GP, MKV, WebM, AVI, WMV, FLV and MPEG videos, and MP3, M4A, AAC, FLAC,
  WAV, Ogg and Opus audio files. A PNG picture named `.jpg` isn't counted, because it is still a picture.
- **Media that can't be read** uses what scans already read: the size of photos and the length of videos and audio
  files. Scans read videos and audio files only when ffmpeg is installed.
- The names are checked against the rules of every system, even when your server doesn't apply them to the names
  that you type in SFE ([Names that can't be used](managing-files.md#names-that-cant-be-used)).

## Who can use it

Everyone who can search the library can open the page: it needs no right of its own, only the right to browse the
library (`library.browse`). Each person sees only the files that they are allowed to see. Deleting and renaming
need their usual rights.

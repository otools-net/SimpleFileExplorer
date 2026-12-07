# Duplicates & moves

**Administration › Duplicates & moves**: identical files, similar videos and pictures, and files with tags, ratings or
favourites that were moved or renamed.
All four work from the index, so [scan](../user-guide/scanning.md) folders to keep it current. Click a name to open
the file, or its folder to browse there. A right click on a file opens its menu: **Open in new tab**, **Open
containing folder** (also in a new tab), **Download** and **Copy full path**.

## Duplicates

![Duplicates](../images/admin-tracking-duplicates.png)

Groups of indexed files with the same size and fingerprint, biggest first, with the space the extra copies take
(right `tracking.duplicates`).

- **Only in “folder”** compares only the folder being browsed.
- The fingerprint (read by scans, [Scanning › Indexing](scanning.md#indexing)) covers the first and the last megabyte
  and the size, so large files differing only in between can show up; files indexed without one are not compared.
- **Remove** moves a copy to the [trash](file-management.md#trash) and adds its tags and the accounts'
  [favourites](../user-guide/browsing.md#favourites-and-ratings) to the copy you keep (right
  `tracking.duplicatesRemove`). If the copy you keep has no rating, it also gets the rating of the removed copy.
  **Undo** in the message puts the copy back, and so does **Restore** on the trash page, with its own tags, rating
  and favourites. SFE first compares the two files byte for byte and refuses two paths
  to the same file (folder link, junction, hard link), so an identical copy always remains. When the space deletes
  permanently (`Files:DeletePermanently`), the copy is deleted for good instead, and the confirmation says so.

## Similar videos

![Similar videos](../images/admin-tracking-similar.png)

Videos showing the same pictures in other files (another resolution, bitrate or format, or trimmed), which
**Duplicates** can't see (right `tracking.similar`).

- They are compared frame by frame from their [trickplay](trickplay.md), so **turn trickplay on** for the folders to
  check; the summary says how many videos were compared.
- The first video of a group is the longest; the others show their **match**: the frames they share with it, in percent
  of the longer of the two (another resolution ≈ 100 %, a copy cut by a tenth ≈ 90 %, a short excerpt stays low).
- **Compare now** runs the comparison in the background; its result is kept until the next one or a restart.
- Not found: clips shorter than three trickplay intervals, cropped, mirrored or sped-up copies. Videos that look alike
  all along (a still screen) can match each other.
- Nothing is deleted from this page.

## Similar pictures

![Similar pictures](../images/admin-tracking-pictures.png)

This page lists pictures that look like other pictures but are different files: a copy made smaller, saved again at
another quality or in another format, or with a little cut from its sides. **Duplicates** can't find these copies,
because their bytes differ. The page needs the right `tracking.similar`, as similar videos do.

- SFE makes a *fingerprint* of each picture from its thumbnail: the thumbnail is shrunk to 9 × 8 grey pixels, and the
  fingerprint records which pixels are brighter than the pixel to their right. Copies of a picture get nearly the
  same fingerprint. The background task **Picture fingerprints** makes them
  ([Background tasks](background-tasks.md)). It runs by itself after each scan, and it makes the thumbnail of a
  picture first if the picture has none yet. Pictures without a thumbnail (in a folder that is left out of
  thumbnail generation, or when thumbnails are turned off) and plain pictures, such as a blank page, get no
  fingerprint and are not compared.
- **Compare now** compares the fingerprints in the background. Its result is kept until the next comparison or a
  restart. The summary says how many pictures were compared, and how many were still waiting for their fingerprint.
- The first picture of a group is the *reference*: the picture with the most pixels, and then the biggest file. The
  other pictures show how alike their fingerprint and the reference's fingerprint are. A copy made smaller, saved
  again or cut by a few percent at its sides is usually 93 % alike or more, and different pictures are about 50 %
  alike. A picture joins a group when it is alike to any picture of the group, so a picture can be less alike to the
  reference than the setting asks.
- **Remove** works as on the **Duplicates** page when **Allow deleting copies** is on (right
  `tracking.duplicatesRemove`): the picture goes to the trash, and the picture that you keep gets its tags,
  favourites and rating. SFE does not compare the bytes here, because they differ, so look at the two pictures before
  you remove one. You can only keep a picture of the same group.
- Not found: mirrored or rotated copies, copies cut by a large part, and copies with other colours or other
  brightness. Photos of one scene that were taken a moment apart can be listed as similar, mostly with a low
  **Smallest likeness**.

## Moved files

![Moved files](../images/admin-tracking-missing.png)

This page lists the files that a scan no longer found (moved, renamed, or on a drive that was unplugged) and that
had tags, a [rating](../user-guide/browsing.md#favourites-and-ratings), a place in someone's favourites or a
[description](../user-guide/descriptions.md). It needs the right `tracking.missing`. Instead of losing their tags,
rating, favourites and description, these files are kept as *missing*. When a missing file is relinked, the file that
it is relinked to gets its tags and favourites, and its rating and description too, unless that file already has its
own.

- After each scan, a missing file with exactly one likely new place (same size and fingerprint, indexed after it; same
  name wins ties) gets its tags back there, with its thumbnail and trickplay. An identical copy indexed at the same
  time can be taken for it: the tags then go to a file with the same content.
- The others wait in the list: relink them to a candidate or any file (**Choose file…**), or **Forget** them.
- **Relink now** runs the matching again (for instance after scanning by hand); **Forget all** empties the list.

## Settings

![Duplicates & moves › Settings](../images/admin-tracking-settings.png)

Right `settings.tracking`; in the configuration under `Sfe:FileTracking`.

| Setting | Default | |
|---|---|---|
| **Smallest file (KB)** (`Duplicates:MinimumKilobytes`) | 1 | Smaller files are left out; 0 compares every file |
| **Groups per page** (`Duplicates:GroupsPerPage`) | 50 | Groups loaded at a time (up to 500) |
| **Allow deleting copies** (`Duplicates:AllowRemove`) | on | Shows **Remove** on each copy, and on each similar picture |
| **Smallest match (%)** (`SimilarVideos:MinimumPercent`) | 80 | Smallest match (50 to 100) to list two videos as similar; applies from the next comparison |
| **Smallest likeness (%)** (`SimilarPictures:MinimumPercent`) | 90 | How alike (84 to 100) the fingerprints of two pictures must be to list them as similar; applies from the next comparison |
| **Keep the tags, ratings and favourites of moved files** (`Relink:Enabled`) | on | Keeps the files with tags, a rating or favourites that are no longer found as missing. When off, they lose them |
| **Recognise files without a fingerprint by name** (`Relink:MatchByName`) | on | Matches files without a fingerprint on name, size and date (catches a move, not a rename) |
| **Remember missing files for (days)** (`Relink:RetentionDays`) | 30 | Missing files not found again in that time are forgotten; 0 = keep them |

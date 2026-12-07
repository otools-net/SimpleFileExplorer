# Search syntax

The terms of the [search box](../user-guide/search.md). Search is case-insensitive and covers the current folder and its
sub-folders; it only finds indexed files.

| Query | Meaning |
|---|---|
| `cat dog` | name contains both |
| `cat, dog` | either one |
| `cat -kitten` | exclude a word (per alternative) |
| `s:>1gb`, `s:<=10mb`, `s:=0b`, `s:700mb` | size larger / smaller / exact / about (units b, kb, mb, gb, tb; mb by default) |
| `e:mp4` | extension |
| `type:image`, `type:video`, `type:audio`, `type:other` | photos / videos / audio files / every other file, by extension ([Types of file](#types-of-file)) |
| `w:>=1920`, `h:<720`, `r:>720x1024`, `r:1920x1080` | width / height / both sides of a photo or video, in pixels (`<`, `<=`, `>`, `>=`, `=`; none = exactly) |
| `r:hr`, `r:lr` | photos and videos of high / low resolution, as the HR/LR marks say |
| `d:>10m`, `d:<=30s`, `d:1h`, `d:>1:30:00` | videos and audio files longer / shorter / about that long (units s, m, h; m by default; or a clock `m:ss`, `h:mm:ss`) |
| `*holiday 2020` | match the whole path instead of the file name |
| `t:beach`, `tag:"science fiction"`, `t:science_fiction` | tagged with it, or with a tag inheriting from it (the search box suggests tags) |
| `special:untagged` | files without tags |
| `fav:yes`, `fav:no` | your own favourites (**My favourites**) / the other files ([Favourites and ratings](#favourites-and-ratings)) |
| `watched:yes`, `watched:no` | the video and audio files that you watched to the end, and the documents that you read to the end / the other files ([Favourites and ratings](#favourites-and-ratings)) |
| `read:yes`, `read:no` | another name for `watched:yes` and `watched:no`, for documents |
| `rating:4`, `rating:>=4`, `rating:<3`, `rating:none` | the files rated 4 stars / 4 or more / fewer than 3 / with no rating (`<`, `<=`, `>`, `>=`, `=`; none = exactly) |
| `taken:2024`, `taken:2024-07`, `taken:2024-07-14`, `taken:>=2024`, `taken:2024-07-01..2024-07-31` | photos and videos taken in that year / month / on that day / from 2024 onwards / between the two dates (`<`, `<=`, `>`, `>=`; [Photo details](#photo-details)) |
| `camera:"X100V"`, `camera:canon` | taken with a camera whose make or model contains the text |
| `iso:>3200`, `iso:100` | taken at an ISO above 3200 / at ISO 100 (`<`, `<=`, `>`, `>=`, `=`; none = exactly) |
| `gps:yes`, `gps:no` | photos and videos that say where they were taken / the other files |
| `artist:"Nina Simone"`, `album:blue`, `genre:jazz` | audio files whose artist (or album artist) / album / genre contains the text ([Music tags](#music-tags)) |
| `year:1994`, `year:<2000`, `year:1990..1999` | audio files released in 1994 / before 2000 / from 1990 to 1999 (`<`, `<=`, `>`, `>=`, `=`; none = exactly) |
| `desc:beach`, `desc:"by the sea"`, `desc:yes`, `desc:no` | files whose description contains the text / have a description / have none ([Descriptions](#descriptions)) |
| `health:temp`, `health:broken`, `health:badext`, `health:name` | temporary and junk files / media that can't be read / content that doesn't match its extension / names that other systems refuse ([Library health](#library-health)) |
| `-t:work`, `-e:jpg`, `-s:>1gb`, `-r:1920x1080`, `-d:>1h`, `-type:video`, `-special:untagged`, `-gps:yes` | a `-` before any term finds the files that term doesn't: not tagged with it, any other extension, not larger than 1 GB, not exactly 1920×1080, not longer than an hour, not a video, with at least one tag, without a place |
| `"a, b"` | double quotes keep spaces and commas in a term |

A search holds at most 40 terms in all (words, filters and tags, every alternative counted; a quoted phrase is one)
and 1 000 characters: a longer one is refused with that reason. Each term is one more comparison of every file.

## Names and paths

- A file's name is searched without its extension: use `e:` for the extension (`clip.mp4` as a name finds nothing; the
  [explanation](../user-guide/search.md#explanations) points that out).
- `*` only counts at the start of the query, and then applies to every alternative.

## Types of file

`type:` finds files by kind: `image` (photos), `video`, `audio`, or `other` (everything that is none of the three). The
kind comes from the extension, by the same lists as the listing's icons and previews
([Scanning › File types](../administration/scanning.md#file-types)): change a list and searches follow at once, without a scan.
Several `type:` terms in one alternative are either-or, like `e:`: `type:image type:video` finds photos and videos.
`-type:video` finds everything but videos; `-type:image -type:video` neither photos nor videos. An unknown kind
(`type:folder`) is ignored, as the [explanation](../user-guide/search.md#explanations) points out.

## Resolutions

`w:` compares the width, `h:` the height, `r:` both at once, so `r:>720x1024` finds pictures wider than 720 **and**
taller than 1024 pixels. They are the sides of the picture as shown (a portrait phone photo or video counts as
portrait). Only photos and videos whose resolution a scan has read are found.

An excluded resolution finds everything else, files whose resolution is not known included: `-w:1920` lists documents
too; `-w:1920 w:>0` keeps only the photos and videos of another width. `-r:1920x1080` leaves out the files that are 1920
wide **and** 1080 high, not every file 1920 wide.

`r:hr` finds the photos and videos whose shorter side reaches the high-resolution threshold of its kind (1500 pixels for
photos, 720 for videos by default; [Interface › Browsing](../administration/interface.md#browsing)), `r:lr` the ones
whose resolution is known and below it. They are not opposites: files of unknown resolution are neither.

## Durations

`d:` compares how long a video or audio file lasts. A number is in minutes unless it ends with `s` (seconds) or `h`
(hours): `d:>90` and `d:>1.5h` are the same. A clock reads like a player's: `d:1:30` is a minute and a half,
`d:<1:30:00` under an hour and a half.

Without an operator, the duration is "about": `d:10` finds 9½ to 10½ minutes, `d:1h` half an hour to an hour and a
half, `d:45s` 44½ to 45½ seconds; `d:=` is the exact second.

Only videos and audio files whose duration a scan has read are found; `-d:>1h` also lists everything else (photos,
documents), `-d:>1h d:>0` only the shorter videos and songs; add `e:mp3` (or another extension) to keep one kind.

As for `e:`, `s:` and the others, a full-path search for a drive (`*D:\Movies`) takes `D:` as a duration: search
`*\Movies` instead.

## Tags

`t:` matches a tag's name, shorthand or aliases, and includes the tags inheriting from it. Double quotes in a tag name
are ignored: `t:"12 Vinyl"` finds the tag `12" Vinyl`. Files with a hidden tag (like **Archived**) only show up when the
search names that tag or a parent of it.

## Favourites and ratings

`fav:` reads the favourites of the account that searches, never those of other accounts
([Favourites and ratings](../user-guide/browsing.md#favourites-and-ratings)). It is not the built-in tag
**Favorite**: that tag is shared by everyone in the space, and `t:Favorite` finds the files that have it. A visitor without an account has no
favourites, so `fav:yes` finds nothing for a visitor. `rating:` reads the rating of each file, which is the same for
everyone in the space, so a visitor finds the same rated files as you. A comparison such as `rating:<3` only finds
the files that have a rating, and `-rating:<3` also finds the files without a rating. `rating:0` is the same as
`rating:none`. A malformed term (`fav:maybe`, `rating:9`) is left out of the search. The files of connections have
no favourites nor ratings, so these terms find none of them. To list the best-rated files first, sort a search by
**Rating**, in descending order.

`watched:` reads what the account that searches watched, as `fav:` reads its favourites
([Resume and watched files](../user-guide/video-player.md#resume-and-watched-files)). `watched:yes` finds the files
that you played to the end or marked as watched, and `watched:no` finds every other file, so combine it with a type:
`watched:no type:video` lists the videos that you haven't watched yet. A visitor without an account has watched
nothing, so `watched:yes` finds nothing for a visitor.

PDF documents and books that you read to their last page count too
([Where you stopped reading](../user-guide/text-files.md#where-you-stopped-reading)). `read:` is another name for
`watched:`, so `read:yes` and `watched:yes` find the same files. For example, `read:no e:pdf` lists the PDFs that you
haven't read yet.

## Photo details

Scans read the details that cameras and phones save in photos and videos: the date taken, the camera, the ISO and the
place ([Photo details](../user-guide/browsing.md#photo-details)). These terms search those details.

- `taken:` takes a year (`taken:2024`), a month (`taken:2024-07`) or a day (`taken:2024-07-14`). Without an operator,
  it finds the whole year, month or day. With an operator, it compares with that period: `taken:<2024` finds the
  photos taken before 2024, `taken:<=2024` those taken by the end of 2024, `taken:>2024-07` those taken after July
  2024, and `taken:>=2024-07` those taken from 1 July 2024 onwards. Two dates joined by `..` find everything from the
  start of the first one to the end of the second one: `taken:2024-07-01..2024-07-31` is the same as
  `taken:2024-07`, and `taken:2020..2024` covers five years.
- The date is the time that the camera's clock showed where the photo was taken, not the time in the server's time
  zone. So a photo taken at 23:30 on 31 December in Tokyo is found by `taken:2024-12-31`, wherever the server is.
- `camera:` finds the text in the camera's make or its model, without case: `camera:canon`, `camera:"EOS 5D"`. When
  the text holds a space, it is also looked for in the make and the model together, so `camera:"apple iphone"` finds
  Apple's "iPhone 13".
- `iso:` compares the ISO (the sensitivity) with a number. `gps:yes` finds the photos and videos that say where they
  were taken, and `gps:no` every other file.
- A comparison only finds the files that have the detail. `-taken:2024` also finds the documents, the photos without
  a date and the files whose details haven't been read yet. Add `taken:>=1800` to keep only the files with a date.
- A malformed term, such as `taken:July`, `taken:2024-13` or `iso:high`, is left out of the search.
- Right after an update to 2.1, SFE reads the details of the photos and videos that are already in the library, in the
  background ([Background tasks](../administration/background-tasks.md)). Until that task ends, these terms don't
  find every photo.
- The files of connections have no photo details, so these terms find none of them, and the **Date taken** sort keeps
  them in path order.
- To list the photos in the order they were taken, sort a search by **Date taken**.

## Music tags

Scans read the tags that music files hold: the title, the artist, the album, the track number, the year and the
genre ([Music tags](../user-guide/video-player.md#music-tags)). These terms search those tags.

- `artist:` finds the text in the artist's name, without case: `artist:simone`, `artist:"Nina Simone"`. It also looks
  in the artist of the whole album, so `artist:"various artists"` finds the songs of a compilation.
- `album:` finds the text in the album's title, and `genre:` in the genre: `album:"kind of blue"`, `genre:jazz`.
- `year:` compares the year of release with a year: `year:1994` finds the songs of 1994, `year:<2000` those released
  before 2000, and `year:>=2000` those released in 2000 or later. Two years joined by `..` find both years and every
  year between them: `year:1990..1999` finds the songs of the nineties.
- A term only finds the files that have the tag. `-genre:jazz` also finds the photos, the documents, the songs
  without a genre and the songs whose tags haven't been read yet.
- A malformed term, such as `year:soon`, `year:1999..1990` or `artist:` without a text, is left out of the search.
- Right after an update to 2.1, SFE reads the tags of the audio files that are already in the library, in the
  background ([Background tasks](../administration/background-tasks.md)). Until that task ends, these terms don't
  find every song.
- The files of connections have no music tags, so these terms find none of them, and the **Artist** sort keeps them
  in path order.
- To list the songs by artist, sort a search by **Artist**.

## Descriptions

A file can have a description, which everyone in the space who can see the file reads
([Descriptions](../user-guide/descriptions.md)). These terms search the descriptions.

- `desc:` finds the text in the description, without case: `desc:beach`, `desc:"by the sea"`.
- `desc:yes` finds the files that have a description, and `desc:no` the files that don't. To look for the word "yes"
  or "no" itself, put it in quotes: `desc:"yes"`.
- `-desc:beach` finds the files whose description doesn't contain the text, and also the files without a
  description.
- `desc:` without a text is left out of the search.
- The files of connections have no descriptions: only `desc:no` finds them.

## Library health

The `health:` terms find files that often need tidying. The [Library health](../user-guide/library-health.md) page runs
them for you and counts what they find.

- `health:temp` finds temporary and junk files by their names: `.tmp`, `.temp`, `.crdownload` and `.part` files,
  `Thumbs.db`, `ehthumbs.db`, `desktop.ini`, `.DS_Store`, names that start with `._`, and the lock files of office
  programs (`~$…`, `.~lock.…`). By default, scans skip hidden files, `Thumbs.db` and `desktop.ini`, so the index
  doesn't hold them ([What to scan](../administration/scanning.md#what-to-scan)).
- `health:broken` finds the photos whose size, and the videos and audio files whose length, a scan tried to read and
  couldn't. The files that no scan has read yet aren't found.
- `health:badext` finds the files whose first bytes aren't what their extension says, and `health:name` the names that
  Windows or other systems refuse. Both come from checks that scans make, so a file that no scan has checked yet
  isn't found.
- Empty files have no term of their own: `s:=0` finds them. (`s:0` without `=` means "about 0 MB", so it also
  finds small files.)
- A malformed term, such as `health:good`, is left out of the search. The files of connections are never found by
  `health:badext`, `health:name` or `health:broken`, because syncs don't read their content.

## Languages

On SQLite, case-insensitive matching covers ASCII letters only: `русский` or `ESPAÑOL` don't find `Русский` or
`Español`. SQL Server's case-insensitive collation does, and so does PostgreSQL.

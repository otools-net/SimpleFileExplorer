# Search

The search box in the top bar searches the **index** of the folder you are in and its sub-folders: of the library, or
of the [connection](../administration/connections.md#searching-a-connection) you are browsing. The grey chip at its
end (`in 2024 Beach trip`) says where; while a search shows, click it to choose where to search: **this folder**, **all
of** the library or the connection, or **Everywhere** (when you use connections). Results update as you type once the
query has more than 3 characters; press Enter to search shorter ones.

![Search results with the explanation open](../images/search-explain.png)

Search only finds indexed files: **Scan this folder** in the ⋮ menu brings the index up to date
([Scanning](scanning.md)).

## The query language

| Query | Meaning |
|---|---|
| `cat dog` | name contains both |
| `cat, dog` | either one |
| `cat -kitten` | exclude a word |
| `s:>1gb`, `s:<=10mb`, `s:700mb` | size larger / smaller / about |
| `e:mp4` | extension |
| `type:image`, `type:video`, `type:audio`, `type:other` | photos / videos / audio files / anything else |
| `w:>=1920`, `h:<720`, `r:1920x1080` | width / height / both sides, in pixels |
| `r:hr`, `r:lr` | high / low resolution, as the [HR/LR marks](browsing.md#resolutions-durations-and-hrlr-marks) say |
| `d:>10m`, `d:1:30` | videos and audio longer than 10 minutes / about a minute and a half |
| `*holiday 2020` | match the whole path instead of the file name |
| `t:beach`, `t:"science fiction"` | tagged with it, or with a tag inheriting from it |
| `special:untagged` | files without tags |
| `fav:yes`, `rating:4`, `rating:>=4`, `rating:none` | your [favourites](browsing.md#favourites-and-ratings), the files rated 4 stars, 4 stars or more, no rating |
| `taken:2024-07`, `taken:>=2024`, `camera:"X100V"`, `iso:>3200`, `gps:yes` | photos and videos taken in July 2024 / from 2024 onwards, with that camera, at an ISO above 3200, that say where they were taken ([Photo details](../reference/search-syntax.md#photo-details)) |
| `artist:"Nina Simone"`, `album:blue`, `genre:jazz`, `year:1990..1999` | audio files by that artist, on an album whose title contains "blue", of that genre, released in the nineties ([Music tags](../reference/search-syntax.md#music-tags)) |
| `health:temp`, `health:broken`, `health:badext`, `health:name`, `s:=0` | temporary and junk files, media that can't be read, content that doesn't match its extension, names that other systems refuse, empty files ([Library health](library-health.md)) |
| `-t:work`, `-e:jpg` | a `-` before any term finds the files that term doesn't |

Search is case-insensitive. Every term, its units and the fine print are in the
[search syntax reference](../reference/search-syntax.md). The **?** button in the box opens a summary by theme, with a few
tips; click an example to add it to your search. You can also open it with **Search syntax** in the list of keys,
which the `?` key shows ([Keyboard](keyboard.md)).
On narrow phones it gives way to the explain button while a search shows: clear the box to get it back.
Press `/` to jump to the search box.

![The search syntax summary](../images/search-help.png)

## Explanations

Not sure what a query does? The speech-bubble button in the search box (shown while it has text) puts the search into
words under the location, updated as you type: words, tags, extensions and sizes each get their own colour, AND / OR /
NOT are spelled out, and parts that are ignored or don't work as they may seem (an invalid size, `-e:mp4`, a `*` not
at the start, `clip.mp4` as a name) are pointed out. It stays open until you close it (remembered per browser). An
administrator can remove the button for everyone ([Interface › Search](../administration/interface.md#search)).

## Results

![Search results](../images/search-results.png)

- Each result shows its folder under its name: click the folder to browse there.
- The count of matches shows in small grey numbers at the end of the box (`10,000+` beyond 10,000); hover it for the
  words. It disappears while you change the query, until the new results are in.
- Results are grouped by folder (sort **Path**) unless you pick another sort: name, date modified, size, type,
  **Duration**, **Resolution** (width × height, the number of pixels), **Rating** (the stars of the
  [rating](browsing.md#favourites-and-ratings)), **Date taken** (when the photo or video was taken, as its
  [details](browsing.md#photo-details) say) or **Artist** (the artist that the tags of an audio file name, then the
  path), in either direction. Name and type sorts use the database order, not the natural number order used when
  browsing.
- Sorted by duration, resolution, rating, date taken or artist, the files whose value is known come first, in the
  order you chose (shortest or longest first, smallest or largest first, fewest or most stars first, oldest or newest
  first, A to Z or Z to A), then every other file (photos for a duration, documents, files a scan hasn't read yet,
  files without a rating, a date or an artist) by path. When each album has its own folder and the names of its files
  start with the track number, the **Artist** sort lists the songs by artist, then by album, then by track. These
  five sorts, like Path, are only offered for searches: a folder lists its files from disk, where durations,
  resolutions, ratings, dates taken and artists are not known. To sort the videos of a folder (and of its
  sub-folders) by
  length, search `type:video` in it.
- Pressing Enter on the search already shown keeps the results and your place.
- Files with a hidden tag, like **Archived**, only show up when the search names that tag (or a parent of it).
- The [tag button next to the location](tags.md#a-whole-folder-or-every-search-result) tags every result at once.

## Saving a search

![Naming a search to save in the quick links](../images/search-save.png)

You can keep a search that you run often in your [quick links](browsing.md#quick-links). While its results are shown,
click the pin button in the search box. You can also right-click the page, or tap **⋯** at the end of the path's
line on a phone, and choose **Save this search…**. On a phone, only this menu has it. SFE asks for a name and proposes the search in words. Change the name if you
want, then click **Save**.

![A saved search in the quick links](../images/saved-search.png)

- The quick links show a saved search with a magnifier. A click runs the search again, in the same folder and in the
  same order as when you saved it.
- The menu of a saved search (right click, or **⋮**) runs it in a new tab, renames it, and tags every file that it
  finds (**Tag every match…**, as the [tag button](tags.md#a-whole-folder-or-every-search-result) does). You move and
  remove a saved search as you move and remove any other quick link.
- The **Saved searches** card of the [dashboard](browsing.md#dashboard) shows how many files each search finds. Above
  10,000, the card shows `10,000+`.
- Only the library's searches can be saved. A search of a connection, or a search **Everywhere**, can't be saved.
- Saved searches count in the 100 links of your quick links. Like the other quick links, they belong to your account.

## Everywhere

**Everywhere** searches the library and every connection you may use with the same query, each on its own: the results
come in groups, one per place, headed by its name and its count of matches, with its first results.

![Everywhere: the library's matches, then a connection's](../images/search-everywhere.png)

- **Show more** under a group loads more of that place; **Search here** opens the search of that place alone, with
  every sort, the viewer and the tag button.
- Each group loads on its own: a place that is slow, unreachable or asks to wait shows its own message (and
  **Retry**) without holding the others.
- A connection whose index in this space is not made yet, or is being brought up to date, says so: its results may
  miss files until its sync ends.
- Click a result to open its folder, in its place, with the file shown (pictures and videos open in the viewer); its
  menu (right click, or a long press) opens that folder in a new tab too.
- Only the places you may use appear, and folder rules apply as everywhere else. No search sorts the files of several
  places together: the sort you chose applies inside each group.

## Tag suggestions

![Tag suggestions in the search box](../images/search-tag-suggestions.png)

While you type a `t:` term the box suggests matching tags (by name, shorthand or alias), with their parent. Pick one
with the mouse or the arrow keys and Enter.

## Search history

![The search history](../images/search-history.png)

The search box remembers your last searches and suggests them again, like a web search engine: all of them, newest
first, when you click into the empty box, then those starting with what you type, followed by those containing it. The
characters you typed show in bold in each suggestion.

- Pick one with the mouse or the arrow keys and Enter (Enter alone still searches what you typed); the × next to a
  suggestion forgets it.
- A search is remembered when you press Enter, pick a suggestion, or leave the box on its results.
- Each browser keeps its own searches, so other devices and visitors don't see them.
- How many are kept (10 by default, 0 = off) and **Clear search history** are in
  [Interface › Search](../administration/interface.md#search).

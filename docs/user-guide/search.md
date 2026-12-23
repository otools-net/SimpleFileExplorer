# Search

The search box in the top bar searches the **index** of the folder you are in and its sub-folders: of the library, or
of the [connection](../administration/connections.md#searching-a-connection) you are browsing. The grey chip at its
end (`in 2024 Beach trip`) says where; while a search shows, click it to choose where to search: **this folder**, **all
of** the library or the connection, or **Everywhere** (when you use connections). Results update as you type once the
query has more than 3 characters; press Enter to search shorter ones.

![Search results with the explanation open](../images/search-explain.png)

Search only finds indexed files: **Scan this folder** in the ⋮ menu brings the index up to date
([Scanning](scanning.md)).

The box keeps only the number of files found and the chip of where it searches. The button at its end (three
sliders) opens the **search options**: **Filters…** ([Filters and counts](#filters-and-counts)), **Explain this
search** ([Explanations](#explanations)), **Save this search…** ([Saving a search](#saving-a-search)) and **Search
syntax**. While the search has filters, the button shows how many.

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
[search syntax reference](../reference/search-syntax.md). **Search syntax** in the search options opens a summary by
theme, with a few tips; click an example to add it to your search. You can also open it with **Search syntax** in the
list of keys, which the `?` key shows ([Keyboard](keyboard.md)), and with **Search syntax…** at the top of the
[filter panel](#filters-and-counts).
Press `/` to jump to the search box.

![The search syntax summary](../images/search-help.png)

## Explanations

Not sure what a query does? **Explain this search** in the search options (offered while the box has text) puts the
search into words under the location, updated as you type: words, tags, extensions and sizes each get their own colour, AND / OR /
NOT are spelled out, and parts that are ignored or don't work as they may seem (an invalid size, `-e:mp4`, a `*` not
at the start, `clip.mp4` as a name) are pointed out. It stays open until you choose **Explain this search** again
(remembered per browser). An administrator can remove the explanation for everyone ([Interface › Search](../administration/interface.md#search)).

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
click the options button at the end of the search box, then choose **Save this search…**. You can also right-click the
page, or tap **⋯** at the end of the path's line, and choose **Save this search…**. SFE asks for a name and proposes
the search in words. Change the name if you want, then click **Save**.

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

## Suggestions

![Suggestions for a word typed in the search box](../images/search-suggestions.png)

While you type a word, the search box suggests what can complete it:

- the names of the search terms that start with the word, such as `taken:` or `type:`, with a few words about what
  each one finds;
- the tags whose name, shorthand or alias starts with the word, as a `t:` term;
- the folders below the folder that you search whose names start with the word. A folder that you pick opens
  instead of being searched.

After the name of a term, the box suggests its values: `type:video`, `fav:yes`, `rating:>=4`, the artists of your
music for `artist:` and the extensions of your files for `e:`. Cameras, albums and genres are not suggested. A `-`
before the word stays in front of the term that you pick.

Use the arrow keys and Enter to pick a suggestion, or press Tab to complete the word with the highlighted
suggestion, or with the first one. Enter alone still searches what you typed, and Esc closes the list. On a phone,
tap the suggestion. The searches that you made before follow the suggestions in the list.

## Filters and counts

![The filter panel with the counts of a search](../images/search-filters.png)

**Filters…** in the search options opens a panel where you can build a search without typing its terms. You can choose the type of file, the date taken, the size, the resolution, the duration, the tags, the
rating, your favourites, the files that you have watched or read, the camera, and the artist, album, genre and year
of music. Click **Search** to run the search. The panel writes the usual terms into the search box, so you can also
change them there, and the bottom of the panel shows the search that it will run.

When you open the panel again, it reads the search back into its fields. The words and the terms that the panel has
no field for, such as `e:mp4` or a term with a `-` before it, stay in the search as they are. The panel can't read a
search with alternatives (`cat, dog`): remove the commas first. If SFE can't read a value that you typed, such as a
size without a number, the panel says so and leaves that value out of the search. **Clear the filters** empties the
fields and keeps the rest of the search.

**Show counts** counts the files that the search finds by type, by extension, by the year when they were taken and
by tag. Click a count to keep only those files: SFE adds the term to the search, runs it, and counts again. SFE
counts the files only when the search finds 10,000 files or fewer, and it stops when counting takes too long. In
both cases the panel says so, and a filter that finds fewer files helps.

On a phone, the panel opens as a sheet from the bottom of the screen.

![The filter panel on a phone](../images/phone-search-filters.png)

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

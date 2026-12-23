# Browsing

The library page lists the folder you are in: its sub-folders first, then its files. Click a folder to open it, a
file to open it in the [viewer](viewer.md).

![A folder in the grid layout](../images/library-grid.png)

The top bar holds, from left to right: the sidebar's button ([quick links](#quick-links), the [folder tree](#folder-tree) and [tags](tags.md#the-tag-sidebar)), **SFE** (back to the library's top folder), the
[search box](search.md), the **View** button ([Layouts](#layouts)), the [notifications](#notifications) bell and the [⋮ menu](signing-in.md#the--menu). Every button shows a hint (and
its keyboard shortcut, if any) when you rest the mouse on it.

## Dashboard

![The dashboard](../images/dashboard.png)

SFE's address alone (a bookmark of the server, a new tab) opens the dashboard: cards with what you use most, side by
side, one under the other on a phone.

- **Files**: the folder **Files** opens: the top of the library or, when you may only see folders further down,
  the first of them. Its folders (the first twelve, by name) each open their listing, and it says how many folders
  and files it holds.
- **Home and quick links**: your [home folder](#home-folder) and your [quick links](#quick-links). A folder opens
  its listing, a file its folder with the file shown (in the [viewer](viewer.md) when it has one); those not there
  any more show faded.
- **Saved searches**: the searches that you [saved in your quick links](search.md#saving-a-search), each with the
  number of files that it finds. A search opens its results.
- **Recently added**: the latest files that were uploaded, made, copied or found by a scan in the folders that you
  can see, grouped as on the [Activity page](activity.md), such as "Ana added 120 files to Photos/2026." Each line
  opens its folder, and **Show all** opens the Activity page. It needs the right `activity.view`.
- **My favourites**: the first ten of your [favourite files](#favourites-and-ratings), sorted by folder. Each file
  opens as a quick link does. **See all … in the library** opens the search of all your favourites.
- **Continue**: the videos, audio files, PDF documents and books that you started and haven't finished, the one
  that you used most recently first, up to twelve. Each one shows where you stopped, with a thin bar for how far
  you got. Click one to open it in the viewer, where it goes on from where you stopped
  ([videos](video-player.md#resume-and-watched-files), [documents](text-files.md#where-you-stopped-reading)). It
  needs the right `account.playback`.
- **On this day**: the photos and videos that were taken on today's date in earlier years, grouped by year, newest
  year first. SFE knows when a photo was taken from its [photo details](#photo-details). Each photo opens in its
  folder, in the viewer. The number beside a year opens a search for every photo and video of that day in that year.
- **Recent files**: the last ten files of the space you opened (in the viewer or a tab of their own), newest first,
  with when. Each opens as a quick link does; one moved or renamed in SFE follows, one deleted shows faded.
  **Forget** empties the list (the files stay). SFE keeps your last 50, for your account only (right
  `account.recentFiles`).
- **Notifications**: the last five messages of the [bell](#notifications), newest first; the bell
  lists them all and acts on them.
- **Tag history**: the tags you last searched for and those of the files you last viewed, as in the sidebar. A tag
  finds its files.
- **Storage**: the space used and free on the disk holding the library, as the sidebar's bar shows it.
- **Uploads**: the uploads under way in this tab (they go on while the dashboard is open) and those a reload cut
  off. Each opens the folder it goes into, where the [operations panel](managing-files.md#upload) pauses, resumes or
  cancels it.
- **Connections**: the [connections](../administration/connections.md) you may use in this space, each opening its files, with
  **sign in again** when it needs it, else **read only** or **read and change**.

For administrators (those with the rights of each), three more cards:

- **Index scan**: the [scan](scanning.md) running now and its counts, or how the last one ended (since the server
  started) and when. Its folder opens the listing, whose scan panel cancels a running scan.
- **Background tasks**: the [tasks](../administration/background-tasks.md) running now, with their progress, then
  those whose last run failed or was cut off by a restart; each opens the Background tasks page, a run its log.
- **Keep alive**: whether the library folder is [kept alive](../administration/keep-alive.md), and the folders not
  answering with why; it opens the keep-alive status.

<img src="../images/phone-dashboard.png" alt="The dashboard on a phone: its cards one under the other" width="300">

Each card shows only with its rights. **Files** (or **SFE**) opens the top of the library; **Dashboard** in the
[⋮ menu](signing-in.md#the--menu) comes back. To open something else at the start, choose **Start page** in your
settings ([My account](../administration/my-account.md) › Settings): **Home folder** (the top of the
library while you have none) or **Top of the library**. Links to a folder, a search or a file still open them, and
reloading a page keeps it.

### Arranging the dashboard

![Arranging the dashboard: arrows on each card, the cards to add above them](../images/dashboard-arrange.png)

**Arrange** (the pencil at the top right) changes which cards show and where:

- each card gets four buttons: up, down, to the other column (on a phone, the second column comes after the
  first), and remove;
- **Add a card** lists the cards you may use that are not on the dashboard; one added goes at the end of the shorter
  column;
- **Save** keeps the layout for your account, on every device and browser; **Cancel** leaves it as it was;
- **Use the space's layout** forgets yours: the dashboard is the space's again.

Administrators (those who may change the space's interface settings) also have **Save for the space**: the layout
then shows to every account of the space that has not saved its own, theirs included. Cards an account may not use
stay out of its dashboard, wherever the layout puts them.

## Layouts

The **View** button in the top bar shows the icon of the layout that you use. Click it to open a panel where you
choose the layout, the [size of the tiles](#tile-size) and, on a computer, whether the [details panel](#details-panel)
shows. Click the button again, click elsewhere or press Esc to close the panel. On a phone, the button shows its icon
only. These are the layouts:

| Layout | |
|---|---|
| **Grid** | Previews in rows, folders as cards with their first pictures (above) |
| **List** | One line per file with a small thumbnail, type, size, resolution and date; best for long folders |
| **One per row** | Large previews, one per row |
| **Timeline** | The photos and videos of the folder and its sub-folders, by the date they were taken ([below](#timeline)) |

![The list layout](../images/library-list.png)

![The one-per-row layout](../images/library-single.png)

Each tile or row shows the file's name, resolution, size and date, its tags (click one to search for it) and, on
hover, a checkbox to [select it](tags.md#several-files-at-once) and a tag button.

Large photos are shown through their thumbnail, which is still. Resting the mouse on a large **animated image** (GIF,
PNG, WebP or AVIF with several frames) plays the image itself over its thumbnail, after a thin bar while it loads; on a
touch screen, press and hold it (a tap still opens it). Only files that are really animated are played. See
[Thumbnails](../administration/thumbnails.md) to turn it off.

Files and folders that are **not indexed yet** (added since the last [scan](scanning.md), or in a folder never scanned)
are shown faded, back to full strength under the mouse; their hint says so. Browsing and viewing them works as usual,
but search, duplicates and tag searches only find them after a scan. Tagging a file, or the files of a folder, indexes
them.

An indexed folder shows how many items the index has **directly inside it** (its files and sub-folders, not what the
sub-folders hold, as of the last scan): in the bottom-right corner of its card, or at the end of its line in the list
layout. Hover the number for its meaning.

### Tile size

In the **Grid** and **Timeline** layouts, the **View** panel has a slider that makes the tiles smaller or larger.
Drag it to the left to see more files at once, or to the right to see each picture in more detail. The folder cards
change size with the tiles. Your browser keeps the size that you choose, so the next folder that you open uses it too.

![Larger tiles, with the slider in the View panel](../images/tile-size.png)

The **Grid** layout shows each picture and video whole, in rows of the same height: a tall photo takes a narrow
tile, and a panorama takes a wide one. SFE knows the shape of each file from the index, so the rows keep their place
while the previews load. A file whose shape SFE doesn't know yet takes the usual shape of the folder's files. If you
prefer tiles that are all the same, press the **Square tiles** button next to the slider. Each picture is then
cropped to fill a square. Press the button again to go back to rows. Your browser keeps this choice too.

![The same folder with square tiles](../images/square-tiles.png)

## Timeline

The **Timeline** layout shows the photos and videos of the folder that you are in and of all its sub-folders, in the
order in which they were taken, newest first. After a search, it shows the photos and videos that the search found.
The other files and the folders are not shown. SFE knows when a photo was taken from its
[photo details](#photo-details): the date that the camera's clock showed.

![The timeline of a folder of photos](../images/timeline.png)

The photos are grouped by month, with the month's name and how many photos and videos it has. The first photo of
each day shows the day in its top-left corner. Photos and videos that don't say when they were taken come last, under
**Without a date taken**.

The bar at the right shows the years. Click the bar, or drag along it, to go to that place at once: the month under the
mouse shows beside the bar. The timeline loads only the photos around the place that you see, so it goes to any month
quickly, even when there are many thousands of photos.

To move by month, press **.** for the month before and **,** for the month after. With Shift (**>** and **<**), you
move by year. The [viewer](viewer.md) and the [slideshow](viewer.md#slideshow) go through the photos in the
timeline's order.

<img src="../images/phone-timeline.png" alt="The timeline on a phone, with the thumb at the right edge" width="300">

On a phone, a thumb at the right edge shows where you are. Drag it up or down to go to another month: the years show
beside it while you drag.

The timeline is your choice in this browser, as the other layouts are. It stays on when you open another folder.
Choose another layout to see the folders again.

## Moving around

![A folder with its folder pictures](../images/library-folders.png)

- The path (breadcrumbs) at the top goes to any folder above. When you may only see one folder deep down, the
  library opens there, and the folders above it are greyed: they only lead to it.
- The buttons before the path go to the **parent folder** (also Backspace or Alt+↑) and to the **previous / next
  folder** of the parent (also `[` and `]`), in the order the parent is sorted by the current sort.
- Once you scroll down past the path, a slim bar under the top bar keeps these buttons and the folder's name (with its
  parent, or the search) in view; click the name to go back to the top.
- The sort button under the path shows the order, for example **↑ Name**. Click it to choose the order (Name, Date
  modified, Size, Type) and its direction (**Ascending** or **Descending**). Searches also sort by Duration,
  Resolution and Path ([Search results](search.md#results)). The order that you choose stays as you go from folder to
  folder, unless a folder keeps an order of its own ([below](#an-order-per-folder)).
- After the path, the **⋯** button opens the folder's menu: its tags, its quick link, its full path and more. The
  **+ New** button next to it makes a new folder or a new file, or uploads files or a folder into the folder that you
  are viewing ([Managing files](managing-files.md#new-folder)).
- Long folders and search results load more items as you scroll. Once you scroll down, a small box at the bottom right
  says where you are: the page, how many items you have scrolled to out of the total, and a bar for the same.
- Reloading the page, or coming back to it (from the viewer, the administration page or the browser's back button),
  brings you back to the item you were looking at.
- With the keyboard: <kbd>Tab</kbd> to an item (or click one), then the arrow keys move to the item beside, above or
  below it, <kbd>Home</kbd> and <kbd>End</kbd> to the first and last loaded, <kbd>Enter</kbd> opens it,
  <kbd>Space</kbd> selects it and <kbd>Shift</kbd>+arrows select the items passed. Until an item has the focus, the
  arrows scroll the page as usual. Press <kbd>?</kbd> to see every key that you can use, and <kbd>Ctrl</kbd>+<kbd>K</kbd> to
  open the [command palette](keyboard.md#command-palette).

## Filtering a folder by name

When a folder holds many items, you can show only the items whose name contains a text. Click the funnel button next
to the sort button, or press <kbd>F</kbd>, and type part of a name. The folder shows the items that match as you type,
and the box tells how many items match out of all the items in the folder, for example "12 of 340 items".

![A folder filtered by name, with the number of matching items](../images/folder-filter.png)

- The filter looks at the whole name, with its extension, so `.mp4` shows the MP4 files. Upper and lower case don't
  matter, and neither do accents: `cafe` finds `Café`. In the folder of a connection, the accents can count, as they
  do in a search there. The text is taken as you type it, so `*` and the
  [search terms](search.md) have no special meaning here.
- The filter acts on the whole folder, not only on the items that are already loaded. Selecting, **Select all**, the
  arrow keys and the viewer's previous and next buttons work on the items that match.
- Press <kbd>Esc</kbd> in the box, or click its **×** button, to clear the filter and see the whole folder again.
- The filter belongs to the folder: it ends when you open another folder or a search. It is not part of the page's
  address, so a link or a reload shows the whole folder.
- To find files in every folder, or by their tags, size or date, use the [search](search.md) instead.

## Folder tree

The sidebar's **Folders** section shows the folders of the library as a tree. Click a folder to open it in the page,
or click the arrow before it to show the folders inside it without leaving the folder you are in. The folder that you
are in is marked, and the tree opens the folders above it so that you can see where you are. Folders that you can't
see are never in the tree.

![The Folders section of the sidebar, with the folder listed marked](../images/folder-tree.png)

- The tree remembers which folders you opened, in this browser. Click the **Folders** heading to fold the tree away,
  and click it again to show it.
- A folder with thousands of folders inside it loads them as you scroll down the tree.
- Drag files or folders from the page onto a folder of the tree to move them there. Hold <kbd>Ctrl</kbd> when you
  drop them to copy them instead. SFE asks first when the move would change who can see the items, as it does for a
  drop on a folder of the page.
- Right-click a folder of the tree to open it in a new tab, paste into it or see its properties.
- With the keyboard: <kbd>Tab</kbd> to the tree, then <kbd>↑</kbd> and <kbd>↓</kbd> go to the folder above or below,
  <kbd>→</kbd> opens a folder in the tree and <kbd>←</kbd> closes it, and <kbd>Enter</kbd> opens the folder in the
  page ([all the keys](keyboard.md#folder-tree)).
- The tree shows the library's folders. While you browse a [connection](../administration/connections.md), it stays there so that you
  can go back to a folder of the library, and a drop on it moves or copies the items into the library.

On a phone, or in a narrow window, the sidebar is a drawer, so the tree is not in it. Tap the tree button at the start
of the path instead: the tree opens in a sheet, and it closes when you tap a folder. To move files on a phone, select
them and choose **Move to…**.

<img src="../images/phone-folder-tree.png" alt="The folder tree in a sheet on a phone" width="300">

## An order per folder

A folder can keep an order of its own: for example, you list your folders by name, but one folder of photos by date.
Choose the order for that folder, then click the sort button and choose **Keep for this folder** at the end of its
menu (**Keep this order for this folder** is also in the folder's **⋯** menu). While the folder keeps its order, the
sort button shows a bookmark and its border is highlighted.

- When you open the folder again, from anywhere, it is listed in its own order. The other folders keep the order you
  chose for them.
- While the folder keeps its order, the sort button's menu changes that order.
- Choose **Keep for this folder** again to forget the folder's order: it is listed in the order of the other folders
  again.
- Each account keeps its own orders, on the server: they follow you to your other browsers and devices, and they
  follow a folder that you rename or move in SFE. A search keeps its own order, as before.

![A folder that keeps its own order](../images/folder-order.png)

## Read-only folders and files

![A folder you can't change: the Read only chip and its hint](../images/read-only-folder.png)

When you can open the files of a folder but not change them, a **Read only** chip follows the counts under the path;
its hint says why, in one sentence:

- this server, or this space, is set so that nobody changes files;
- you are a visitor or use a guest account;
- your rights in this space, or a folder rule on this folder, let you open files only (ask an administrator);
- the folder is behind a link leaving the library, which the server keeps read-only;
- the disk refuses changes: it is mounted read-only, or the server isn't allowed to write in this folder;
- on a [connection](../administration/connections.md#browsing-a-connection): the connection is made read only, it is
  shared with your groups to read only, or the storage refuses changes (a Dropbox folder shared with the account to
  view only).

When you can change the folder, nothing is shown, but a small **lock** marks the files and folders inside that you
can't change: a folder rule makes them read-only for you, or the disk marks the file read-only (it opens, but can't be
saved over); on a connection, what its storage refuses to change. The buttons and menu entries for what you can't do are hidden or greyed, as before; in a folder the disk
refuses, the menu entries that would write there (Rename…, Move to…, Delete…, New folder…, uploads, Paste…) are
greyed with the disk's reason. The [properties](managing-files.md#properties) of an item say, in their **Access**
section, what you may do with it and why not.

## Quick links

![The quick links at the top of the sidebar](../images/quick-links.png)

**Quick links**, at the top of the sidebar, keep the folders and files you use most one click away, like the Quick
access of Windows Explorer. Each account has its own, in each space; visitors without an account have none (right
`account.quickLinks`).

- **Click a folder** to open it; the one you are in is highlighted.
- **Click a file** to open its folder and show it there: pictures, videos and audio open in the [viewer](viewer.md),
  other files are scrolled to and outlined for a moment. Ctrl+click (or the middle button) opens the file in a new tab
  instead.
- A link whose folder or file was moved, renamed or deleted stays in the list, struck through, until you remove it.
- At most 100 links per list.
- The quick links can also hold searches, shown with a magnifier: see [Saving a search](search.md#saving-a-search).

**Adding.** Drag a folder, a file or a breadcrumb of the path onto the quick links, and drop it where it should go: a
line shows the place. Dragging one of several selected files adds all of them. Without dragging:

| Where | Adds |
|---|---|
| **Add to quick links** in the **⋯** after the path, at the top of the listing | the folder you are in |
| **Add to quick links** in the [menu](managing-files.md#the-item-menu) of a folder or file (right click or **⋮**) | that folder or file |
| In the [selection bar](tags.md#several-files-at-once)'s **⋯**, **Add to quick links** | the selected files |
| **Add to quick links** in the [viewer](viewer.md)'s **⋮** menu | the file shown |

A filled pin means the folder or file is a quick link already: click it again to remove it; in the item menu, the entry
reads **Remove from quick links**.

![A folder dragged onto the quick links](../images/quick-links-drag.png)

**Reordering and removing.** Drag a link up or down the list. The × at the end of a link (on hover with a mouse)
removes it; the folder or file itself stays. The pencil button next to **Quick links** turns on the edit mode, with ↑
and ↓ buttons on each link: that is how links are moved on a phone, where pages can't be dragged and dropped.

<img src="../images/phone-quick-links.png" alt="The quick links on a phone, in the edit mode" width="300">

**Connections.** Under the quick links, the sidebar lists the connections to other storage (Dropbox) you may use; one
opens its files in the same listing ([browsing a connection](../administration/connections.md#browsing-a-connection)).
Quick links keep the library's folders and files only.

**Manage tags and Trash.** Near the bottom of the sidebar, **Manage tags** and **Trash** are rows like the quick
links. **Trash** shows how many items the trash holds.

**Space used and free.** At the bottom of the sidebar, a thin bar shows how full the storage of what is listed is: the disk
holding the folder you are in, or the account of the connection you are in ("120 GB used of 500 GB, 380 GB free").
A folder of the library that is a junction, a mounted folder or a link to another disk shows that disk's space, and so
do the folders inside it (on Linux, also a disk mounted on a folder of the library). It turns orange from 85 % used and
red from 95 %; its hint gives the share used. A connection whose storage service doesn't tell shows "Free space not
reported", and one telling only what is used shows no bar. The numbers are read again when you open another folder, a
moment after files are copied, moved, uploaded or deleted there through SFE (by you or anyone else), and every few
minutes while the page is open.

**Storage limit.** If an administrator gave your home folder a storage limit, the bar shows your home folder instead
of the disk while you are in your home folder or in one of its folders ("9 GB used of 10 GB, 1 GB free"). Its hint
says how much of the limit the folder holds. See [Storage limit](#storage-limit).

## Home folder

![Home above the quick links](../images/home-folder.png)

**Home**, at the top of the sidebar, opens your home folder in the space: a folder of your own, or the one your group
gives its members ([set by an administrator](../administration/spaces-and-accounts.md#home-folders)). Without one,
the sidebar shows no Home. Each account has its own, in each space; visitors without an account have none (right
`account.homeFolder`).

- **Set as home folder**, in the [menu](managing-files.md#the-item-menu) of a folder (right click or **⋮**, also the
  menu of the folder you are in), makes it yours, over your group's.
- **Stop using as home folder** in the same menu, or **Use your group's home folder** in the menu of Home, goes back
  to the one your group gives (or to none).
- SFE never makes a home folder: one not made yet, or moved or deleted since, shows faded, and clicking it says so.
  A folder renamed or moved in SFE stays your home folder under its new name.
- Home folders are folders of the space, not of a [connection](../administration/connections.md).

### Storage limit

![The storage bar inside a home folder with a limit](../images/storage-limit.png)

An administrator can limit how much your home folder may hold. Everything in your home folder counts, including its
folders, but the trash doesn't count, and neither do folders outside your home folder that you can write in. The bar
at the bottom of the sidebar shows how full your home folder is while you are in it.

When something doesn't fit, SFE refuses it and says how much room is left. This happens when you upload a file, copy
or move something into your home folder, extract an archive, make a zip, save a file in an editor, or send a file
through the [network drive](network-drive.md). An upload that has already started stops if the folder becomes full
meanwhile. To make room, delete files: they go to the trash, and the trash doesn't count. Files that other people send
you through a [link that receives files](sharing.md#receiving-files) count too, if the link's folder is in your home
folder.

While your home folder has a limit, you can't choose another home folder. Ask an administrator to move it or to remove
the limit.

## Favourites and ratings

![Hearts on the favourites, and the empty heart of the photo under the mouse](../images/favourites-tiles.png)

You can add files to your favourites, and you can give files a rating of one to five stars. Your favourites are your
own: each account has its own, so the people who share a space don't see each other's favourites. Visitors without an
account have no favourites (right `account.favourites`). A rating is different: a file has one rating, which everyone
in the space sees. Anyone who can see a file sees its stars, and the people with the right `files.rate` can change
them.

The heart and **My favourites** are not the built-in tag **Favorite** that every space has
([tags](tags.md)). That tag is shared: when someone tags a file with it, everyone in the space sees the tag, and
`t:Favorite` finds the file for everyone. Your heart is only yours, and `fav:yes` finds only your own favourites.

- To add a file to your favourites, click the heart on its picture or on its row. The heart shows when the mouse is
  over the file, and it stays filled on your favourites. Click a filled heart to take the file out of your
  favourites. On a phone, only the filled hearts show: add a file with **Add to my favourites** in its
  [menu](managing-files.md#the-item-menu).
- **Add to my favourites** and **Remove from my favourites** are in the **Organise ▸** menu of a file, and **My
  favourites** is in the selection bar's **⋯** when files are selected. Folders can't be favourites.
- **Rating ▸** in the **Organise ▸** menu of a file gives it one to five stars, or **No rating**. In the
  [viewer](viewer.md#favourites-and-ratings), the stars in its top bar and the keys 0 to 5 do the same. When you
  change the rating of a file, you change it for everyone in the space.
- **My favourites**, under Home in the sidebar, searches the whole library for your favourites. The
  [dashboard](#dashboard) has a **My favourites** card too.
- The search finds them: `fav:yes` finds your favourites, `rating:4` the files with four stars, `rating:>=4` those
  with four or five, and `rating:none` the files that have no rating. A `-` before these terms finds the other files
  ([search syntax](../reference/search-syntax.md#favourites-and-ratings)). A search can also be sorted by
  **Rating** ([search](search.md)).
- A file keeps its heart and its stars when you rename it or move it in SFE.
- A file keeps its rating and its hearts as long as it would keep its tags. If a scan no longer finds such a file,
  because the file was moved or renamed outside SFE, SFE keeps the rating and the favourites, and gives them back
  when it finds the file again ([Moved files](../administration/duplicates-and-moves.md#moved-files)). A file that
  you restore from the trash gets them back too. When you remove a duplicate, the copy that you keep gets the
  favourites of the removed copy, and its rating if the kept copy has no rating of its own.
- A file loses its heart when it is deleted for good. When an account is deleted, its favourites are removed.
- Only the files of the library can have a heart or stars, not the files of a
  [connection](../administration/connections.md).

## Folder pictures

![Folder cards at the top of the library](../images/library-root.png)

In the **grid** and **one per row** layouts, folders are cards showing their first pictures (images, and videos when
thumbnails are available), like a Windows media folder. **Pictures per folder** (default 4, a 2×2 grid; 9 makes a 3×3
grid, up to 16; 0 lists folders compactly) is set in
[Interface › Browsing](../administration/interface.md#browsing) or in your own
[preferences](../administration/my-account.md). Only the folder's own files count, not its sub-folders; a folder
without pictures gets a card of the same size with a folder icon. In a very large folder the pictures come from its
first 5,000 files.

## Resolutions, durations and HR/LR marks

**Resolutions** of photos and videos (e.g. `1920×1080`) are shown before their size in the grid and one-per-row
layouts, under it in the list, and in the viewer, followed by the **duration** of videos and audio files (e.g.
`1:23:45`); in the grid and one-per-row layouts, the duration of a video or audio file is shown in the bottom-left
corner of its preview instead.

![Videos with their thumbnail and duration](../images/library-videos.png)

![Audio files in the list layout, with their durations](../images/library-audio.png)

An audio file shows its **cover** as its thumbnail: the picture of the album that is saved in the file, as music
programs save it in MP3, FLAC, Ogg and M4A files. A file without a cover shows a picture of its **waveform**, so that
you can see where the music is loud and where it is quiet. SFE makes these pictures with
[ffmpeg](../administration/thumbnails.md), as it does for photos, and keeps them. Without ffmpeg, audio files show
their file icon. SFE reads the whole file to draw its waveform. If that takes longer than the time limit for
thumbnails, which can happen with a long recording on a slow server, the file shows its file icon. SFE then doesn't
try again until the file changes.

Resting the mouse on a video that has [trickplay](../administration/trickplay.md) plays its frames over the thumbnail
(on a phone: press and hold it).

![High and low resolution marks, and the folder's copy-path button](../images/library-marks-copy-paths.png)

With **Mark high and low resolution** on, each photo and video whose resolution is known is labelled **HR** (high
resolution, highlighted) or **LR** (low resolution) in the bottom-right corner of its preview, and on the thumbnail in
the list layout; hover it for the resolution. Photos and videos have their own threshold on the **shorter side**, so
the orientation doesn't matter: by default 1500 pixels for photos and 720 for videos. A 1000×1000 photo is LR but a
1000×1000 video HR; a 2000×1500 photo or a portrait 1500×2000 one is HR, a 854×480 video LR. The searches `r:hr` and
`r:lr` use the same thresholds.

Scans read resolutions and durations ([Scanning › Indexing](../administration/scanning.md#indexing)); the three
displays are switched in [Interface › Browsing](../administration/interface.md#browsing) and in your own preferences.

## Details panel

On a computer, the details panel shows what SFE knows about the selected item, on the right of the listing. To open
or close it, turn on **Details panel** in the top bar's **View** panel, or press **I** or **Alt+Enter** while no text
field has the focus. The panel stays open until you close it, in this browser.

The panel follows the selection:

- When one file or folder is selected, the panel shows a preview of a photo or a video, then the kind of the item,
  the folder that it is in, its size and its dates. It also shows how many previous versions a file has, and how many
  public links you made of it, with a button to see them.
- When several items are selected, the panel says how many files and folders they are, and how much space the files
  take up.
- When nothing is selected, the panel shows the folder that you are in. Click **Count** to see how many files and
  folders the index has below it. In a search, the panel shows the number of results.

You can change some details in the panel itself. Click the heart to add the file to your favourites, or click a star
to rate it. Type in the **Add a tag…** box to give the file a tag, or click the × of a tag to take it away. Each of
these needs the same right as in the rest of SFE. The **Description** section shows the file's
[description](descriptions.md), and **Add a description** or **Edit** writes it in place. For a photo or a video, the
panel shows its
[photo details](#photo-details): first what the index kept, then the rest, once SFE has read the file.

**All properties…** opens the full properties of the item, with the access that you have, a checksum and a count on
the disk. To make the panel wider or narrower, drag its left edge. You can also click the edge and use the arrow keys.
SFE remembers the width in this browser.

On a phone, there is no details panel: open an item's **Properties** from its menu instead.

![The details panel beside the listing, with a photo selected](../images/details-panel.png)

## Photo details

Cameras and phones save details in the photos and videos that they take: when the photo was taken, the camera and the
lens, the exposure, and often the place. Programs that organise photos can add a title and keywords. Scans
read these details, so that you can search by them and sort a search by **Date taken**
([Photo details in the search](../reference/search-syntax.md#photo-details)). When a search is sorted by **Date
taken**, each file shows the date that it was taken instead of the date that it was last changed. The
[timeline](#timeline) shows photos and videos by the date they were taken.

To see the details of a photo or a video, open its **Properties** from its menu, or select it with the
[details panel](#details-panel) open. The **Photo details**
section (**Video details** for a video) shows what the file holds:

- **Taken**: the date and time that the camera's clock showed. SFE never moves this time to your time zone. When the
  file says how far its time was from UTC, the offset follows the time, for example "(UTC+01:00)".
- **Camera** and **Lens**.
- **Exposure**: the exposure time, the aperture, the focal length and the ISO, for example
  "1/250 s · f/2.8 · 35 mm · ISO 3200".
- **Place**: the latitude and the longitude where the photo was taken, for example "38.71400° N, 9.13933° W". SFE
  shows no map and sends the place to no website. To see the place on a map, copy the coordinates into a map program.
- **Title** and **Keywords**.

SFE reads these details from the file each time that you open its properties. If SFE can't open the file at that
moment, the section shows what the index kept (the date, the camera, the ISO and the place) and says so.

![The details of a photo in its properties](../images/properties-photo.png)

## Large photos

Photos larger than **Large image size** (512 KB by default) are shown through their thumbnail in listings, which keeps
them fast. **Full images in one-per-row view** ([Thumbnails](../administration/thumbnails.md), off by default) shows
the images themselves in the **one per row** layout instead, so big previews stay sharp; each photo is then downloaded
whole as you scroll past it.

## Copying full paths

When **Copy full paths** is on (for accounts with the right `files.copyPaths`), buttons copy the full path of an item on
the server, e.g. `D:\Media\Photos\beach.jpg`, to paste it into another program: a button after the location for the
current folder (the folder searched in while searching), **Copy full path** in the menu of each folder and file (right
click or **⋮**), and a button in the viewer for the file shown. Copying also works over plain `http://` from another computer on the network. Folders and files
whose path you copied get a dashed outline in the listing, until the page is reloaded.

It is off by default because it tells every visitor where the library lives on the server's disk.

## Notifications

The messages that show for a few seconds in the corner of the page ("3 items moved to …", "Could not …") are kept
by the bell at the top right, on the library page and on the administration page. Its number counts what you haven't
seen yet: warnings and errors, and anything that came while the page was in the background. Click it to see the list,
newest first, which also marks them as seen (they stay highlighted until the list closes).

![The notification centre: messages of the session, an error and a warning highlighted](../images/notifications.png)

- **Open** (after a move, a copy, an extraction) goes to the folder the items went to, even after the page is
  reloaded. **Undo** stays while the page is open, until that action is undone.
- A background task you started by hand (a scan, a trickplay check, a search for similar videos, a trash purge, a
  connection index) tells you here when it ends, even if it ended while the library page was closed or in the
  background (as long as the server hasn't restarted since). If you may see the background tasks, every run that
  fails is told too. **Open** shows the run and its log in the task history.
- **×** removes one, **Clear all** removes them all.
- Each browser keeps its own, for each account and space: the last 200, for 30 days. Another browser or device starts
  empty, and signing out doesn't clear them, so on a shared computer use **Clear all** before leaving.

On a phone the list opens at the bottom of the screen.

<img src="../images/phone-notifications.png" alt="The notification centre on a phone" width="300">

## Light and dark

![The light theme](../images/library-light.png)

The pages come in dark and light colours. By default they follow the light or dark mode of each device; the server's
**Default theme** and each browser's own choice are in
[Interface › Appearance](../administration/interface.md#appearance) and [My account](../administration/my-account.md).
The separate video player window always stays dark.

## On a phone

<img src="../images/phone-library.png" alt="A folder on a phone" width="300"> <img src="../images/phone-scrolled.png" alt="The compact location bar on a phone" width="300">

The same page adapts to small screens: the sidebar (quick links and tags) becomes a drawer (its button at the top left), the search box
narrows, and the slim location bar appears as you scroll. Tile buttons are always shown, since there is no hover. In
the viewer, swipe to go to the previous or next file. To open SFE from its own icon, or to share photos to SFE from
other apps, install it: see [Phones and the installed app](phones.md).

In the **List** layout a narrow list (a phone, or a small window with the sidebar open) gives each file two lines:
its whole name on the first, its type, size and resolution under it; the tag and ⋮ buttons stay at the end.

<img src="../images/phone-list.png" alt="The list layout on a phone: names on their own line, type, size and resolution under them" width="300">

The folder's buttons beside the path (quick link, tags, upload, new file, new folder, copy full path) give way to one
**⋯** at the end of the path's line: it opens the folder's menu, the same as a right click on the page on a computer
(New folder, New file, Upload, Paste, Select all, Refresh, Tags of this folder, quick link, Copy full path,
Properties…). In a search it holds the search's actions.

<img src="../images/phone-folder-menu.png" alt="The folder's menu on a phone, from the ⋯ beside the path" width="300">

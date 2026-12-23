# Tags

Tags label files so you can find them again: `t:beach` in the [search box](search.md) finds every file tagged
**Beach**. Tags follow [TagStudio](https://github.com/TagStudioDev/TagStudio)'s model.

## How tags work

- A tag has a **name** (not necessarily unique), an optional **shorthand** and **aliases**, all searchable: `t:lol`
  finds files tagged "League of Legends" if "LoL" is its shorthand. Double quotes in a tag name are ignored when
  searching: `t:"12 Vinyl"` finds the tag `12" Vinyl`.
- **Parent tags:** a file tagged `Shrek` (parent `Character`) is found by `t:character` too, through any number of
  levels. Loops are refused.
- **Tell apart with:** a parent can be shown after the name, for example "Freddy (FNAF)".
- **Category** tags group the tags inheriting from them in a file's tag list.
- **Hidden** tags keep their files out of search results unless the search names the tag (or a parent).
- New spaces start with **Favorite** and **Archived** (hidden), under **Meta Tags**. They can be edited, not deleted.
  **Favorite** is a tag like the others, shared by everyone in the space. It is not the heart of
  [My favourites](browsing.md#favourites-and-ratings), which each account keeps for itself.
- Colours come from TagStudio's standard palette.

Tags are created, edited and deleted in [Administration › Tags](../administration/tags.md) (also **Manage tags** under
the tag sidebar, and in each tag dialog), by accounts with the right `tags.manage`. Tagging files needs `tags.assign`.

## One file

![The tags of a file](../images/file-tags-dialog.png)

The tag button on a file (on hover with a mouse; or <kbd>T</kbd> in the [viewer](viewer.md)) opens its tags: type to
add an existing tag or create one, × removes one. Click a tag on a file to edit it, a tag chip in the listing to search
for it. Tagging a file that isn't indexed yet indexes it first.

A right click on a tag chip (on a file, in the sidebar, in the viewer) opens its menu: **Search this tag**, **Search
in new tab**, **Add to the search** or **Leave out of the search** (while searching; else **Search without this
tag**), **Remove from this file** (right `tags.assign`) and **Edit the tag…** (right `tags.manage`).

![The menu of a tag chip](../images/tag-menu.png)

## Several files at once

![Three files selected](../images/selection-bar.png)

Tick their checkboxes (top-left of a tile or folder card, first column of the list, over a folder's icon in a line).
Shift-click selects a range, <kbd>Ctrl</kbd>+<kbd>A</kbd> every file and folder loaded, <kbd>Esc</kbd> clears; the
keyboard selects too ([Moving around](browsing.md#moving-around)). While something is selected, clicking a file or
folder selects it instead of opening it. The coloured bar at the bottom says how many folders and files are selected.
Its **⋯** button has **Select all**, **Tags** (for the files: selected folders are left out; to tag a whole folder,
use **Tag its files…** in its menu), **Add to quick links** (adds them to your
[quick links](browsing.md#quick-links)) and **Rename** when you [may rename](managing-files.md#rename).

With a mouse, you can also draw a rectangle around the items. Press the mouse button on an empty part of the
listing, between or around the tiles, and drag. Every item that the rectangle touches is selected, and the selection
follows the rectangle while you drag. If you drag near the top or the bottom of the window, the page scrolls, so the
rectangle can reach items that were not shown. Hold <kbd>Shift</kbd> or <kbd>Ctrl</kbd> while you start to keep the
items that were already selected and add the new ones. Press <kbd>Esc</kbd> before you release the button to go back to
the selection that you had. A drag that starts on a file or a folder still moves it, as before.

![A rectangle drawn over two photos, which are selected](../images/rubber-band.png)

On a phone, press and hold the first item and slide your finger to the last one
([On phones](managing-files.md#on-phones)).

The bar stays on one line. On a phone or in a narrow window, the count gets shorter first (`5 selected`), then the
buttons that don't fit leave from the right (Download first, Quick links last) into a **⋯ More actions** button at the
end of the bar, which lists them. **Clear**, the count, **Select all** and **Tags** always stay.

![On a phone: the buttons that don't fit, in the More actions menu](../images/selection-bar-phone.png)

![A folder and a file selected](../images/selection-folders.png)

![Tags of several files](../images/files-tags-dialog.png)

**Tags** lists the tags on all of them and on some (with how many): adding a tag puts it on every file, clicking a
partial tag completes it, × removes it from all. The selection is cleared when you open another folder or search.

## A whole folder, or every search result

![Tags of every file of a folder](../images/scope-tags-dialog.png)

The tag button next to the location (right of the breadcrumbs) opens the tags of every file of the folder you are in,
or of every result of the current search (all of them, not only the ones loaded). The tag button on a folder (shown on
hover; always on touch screens) does the same for that folder.

- For a folder, **Include sub-folders** extends it to every file below it.
- The dialog counts the files and shows the tags on all of them and on some; each change (adding a tag, completing a
  partial one, removing one) says how many files it touches and waits for you to confirm it.
- A folder is indexed first, so its files not indexed yet are tagged too (this can take a while for a large tree, and
  is refused while a scan runs); search results are the indexed files the search finds.

## Default tags of a folder

A folder can have **default tags**: every file put into it or into one of its sub-folders gets them, whether it is
found by a scan, created, uploaded, copied or moved there. Open the folder's tags (its tag button, or the one next to
the location) and use **Default tags** at the bottom of the dialog.

![A default tag being added to a folder](../images/default-tags-dialog.png)

- **Add a default tag…** asks whether the files already in the folder and its sub-folders get it now too
  (**Existing files too**), or only the files put there from now on (**New files only**).
- **×** on a default tag asks whether the files already there keep it (**Keep it on the files**) or lose it
  (**Remove it from the files too**).
- A folder's default tags apply to its sub-folders: the dialog of a sub-folder shows them after its own ones, with the
  name of the folder they are set on (change them there).
- A file gets a default tag once, when it arrives: if you take the tag off a file, a rescan doesn't give it back. A
  file moved inside the folder (or renamed) gets nothing again; one moved out keeps its tags.
- A folder with default tags shows a tag with a sparkle next to its item count (with their number when there are
  several; the plain tag button is the one that tags its files), and the folder you are in shows one next to its
  counts. Click it (tap on a touch screen) to see them all; on a phone they show along the bottom of the screen.
  **Change…** there opens the folder's tags.

  ![The default tags of a folder](../images/default-tags-popover.png)
  ![The same on a phone](../images/phone-default-tags.png)
- They follow a folder when it is renamed or moved, go to the trash with it and come back when it is restored.
- Setting them needs the right `tags.folderDefaults`; changing the files already there also needs `tags.assign`.

## The tag sidebar

The sidebar at the left of the library page (a drawer on phones; the button at the top left shows or hides it) shows a
few tags in each section, with their number of files. Click a tag to search for it.

| Section | Shown | |
|---|---|---|
| **Last viewed** | always (while tag history is on) | Tags of the files opened lately |
| **Most popular** | when switched on | The tags with the most files |
| **Last searched** | when switched on (and tag history is on) | Tags searched with `t:` |
| **I feel lucky** | when switched on | Random tags; the ↻ button shows others |

**Most popular**, **Last searched** and **I feel lucky** are off unless switched on: for the whole space in
[Administration › Tags › Settings](../administration/tags.md#settings), or for yourself in **My account ›
Settings › Tags** (**Show “Most popular”**, **Show “Last searched”**, **Show “I feel lucky”**).

Click a section's heading to fold or open it: **Last searched** and **I feel lucky** are folded at first. Each browser
remembers which sections you folded or opened.

The history is shared by everyone using the space; it is turned off or cleared in
[Administration › Tags › Settings](../administration/tags.md#settings).

## When files move

A file's tags survive rescans while it keeps its path, and follow it when it is moved or renamed: see
[Moved files](../administration/duplicates-and-moves.md#moved-files). Files moved or copied to or from a connection
keep their tags too.

## Files of a connection

Files of a connection (Dropbox) take the same tags with the same dialogs; the tags are kept by the space, never in
Dropbox. Tag counts in the tag list and the sidebar count the library's files only. See
[Tags on a connection's files](../administration/connections.md#tags-on-a-connections-files).

![The tags of every file of a Dropbox folder](../images/connection-folder-tags.png)

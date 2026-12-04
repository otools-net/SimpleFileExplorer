# Viewer

Clicking a file in a listing opens it full screen over the page: pictures as they are, videos in SFE's own
[player](video-player.md), audio files in its [audio player](video-player.md#audio-files), [text files](text-files.md) with their lines numbered and their code highlighted, and
[Flash movies](#flash-movies) played as Flash Player did, and [archives](archives.md) (zip, 7z, rar, tar) as folders of
their own. Other files open in a new tab or download, as the browser chooses.

![A picture in the viewer](../images/viewer.png)

At the top left: the file's name, its position in the listing (`5 / 6`), resolution, size, date and duration, and its
tags. Hidden tags such as **Archived** are shown here too.

## Buttons and keys

The top right of the viewer holds three buttons: **Tags**, **⋮** (more actions) and **×** (close).

| Button | Key | |
|---|---|---|
| ‹ / › at the sides | ← / →, mouse wheel down / up, a swipe | Previous / next file of the listing that the viewer shows, skipping the others (the wheel works anywhere but over the video controls and in a text) |
| Tags | T | The file's [tags](tags.md) |
| ⋮ | | The menu below |
| × | Esc, the phone's Back | Back to the listing, scrolled where you were (a click or a tap around the file leaves the viewer open) |

The **⋮** menu offers what applies to the file shown (Esc closes it). A right click on the picture, the video or the
audio player opens the same menu (documents keep their own right click, or the browser's menu). For a video or an audio
file, the [player's controls](video-player.md#its-menu) come first. Then come the entries of the viewer itself:

| Entry | Key | |
|---|---|---|
| Actual size / Fit to the screen | Z | Pictures larger than the screen: [100%](#actual-size) or whole again |
| Open in a new window | W | Videos: moves the video to a [window of its own](video-player.md#its-own-window) |
| Copy link at this time | | Videos: copies a link that plays the video from where it is now |
| Open in … | | Videos and audio: an [external player](video-player.md#external-player) such as VLC |

After a line, the menu has the same entries as the file's [item menu](managing-files.md#the-item-menu) in the listing:
**Open in new tab**, **Edit picture…**, **Cut**, **Copy**, **Rename…**, **Move to…**, **Copy to…**, **Tags…**, the quick
links, **Download**, **Copy full path**, **Delete…**, **Properties** and the others that apply. They act on the file
shown, never on the files selected in the listing. An entry that your rights don't allow is greyed out, and its hint
says why. The keys of the listing work on the file shown too:

| Key | |
|---|---|
| E | **Edit picture…**: opens a picture in the [picture editor](picture-editor.md) |
| T | **Tags…** |
| F2 | **Rename…** |
| Del | **Delete…** (Shift+Del deletes it for good) |
| Ctrl+X, Ctrl+C | **Cut**, **Copy**: keeps the file, to paste it into a folder of the listing |
| Alt+Enter | **Properties** |

When you rename the file shown, the viewer shows it under its new name. When you delete it or move it to another
folder, the viewer shows the next file, or the one before it if there is no next file. When no file is left, the
viewer closes.

![The viewer's menu, from a right click on the picture](../images/viewer-menu.png)

Photos larger than **Large image size** ([Thumbnails](../administration/thumbnails.md)) are shown through their
thumbnail, in the viewer as in the listings.

## Actual size

A picture larger than the screen is shrunk to fit it, and the pointer turns into a magnifier over it. Click it (or press
<kbd>Z</kbd>, or **Actual size** in the **⋮** menu) to see it at its actual size, 100%, with the point clicked staying under the
pointer. The pointer then becomes a hand: drag the picture (with the mouse, or a finger on a touch screen) to look
around it, or scroll it with the mouse wheel (<kbd>Shift</kbd> + wheel: sideways). A click without dragging, **Fit to the screen**,
<kbd>Z</kbd> or <kbd>Esc</kbd> show it whole again. Moving to another file shows it whole too.

![A picture at its actual size, being dragged](../images/viewer-actual-size.png)

On a phone or a tablet, spread **two fingers** on a picture to zoom into it, as far as its actual size (or three times
the screen for a small one), and bring them together to make it smaller; let go near its first size and it fits the
screen again. One finger then moves it around.

A large photo shown through its thumbnail can be seen at its actual size once its original has loaded.

## Flash movies

Flash movies and games (`.swf`) play in the viewer, through [Ruffle](https://ruffle.rs), a Flash Player emulator that
comes with SFE: nothing to install, and nothing is fetched from the internet. They also have a
[page of their own](text-files.md#a-page-of-its-own) (**Open in new tab**).

![A Flash movie in the viewer](../images/flash-viewer.png)

| Button | |
|---|---|
| ▶ / ❚❚ | Plays or pauses the movie |
| ⟳ | Plays it again from the start |
| Speaker, slider | Mutes it, or sets its volume (this browser keeps both) |
| Full screen | The movie fills the screen (<kbd>Esc</kbd> leaves it) |

- The bar at the bottom tells what the movie is: its ActionScript version (1/2 or 3), its Flash version, its size and
  its frame rate.
- Click the movie to play with the keyboard. Inside the movie, <kbd>Esc</kbd> gives the keys back to the viewer, and a
  second <kbd>Esc</kbd> closes it. A right click opens Ruffle's own menu.
- A movie may load the files of its own folder and its subfolders (other levels, music, data), as on the website it
  came from; it can read nothing else, can't open other sites, and never acts as you (it can't change anything in SFE).
- Most animations and older games play well; some newer games (ActionScript 3) don't yet. A movie Ruffle can't play
  offers **Download** instead.
- On a phone, Ruffle shows a keyboard when the movie asks for text; games played with the arrow keys need a real
  keyboard.
- An administrator can turn Flash movies off ([Playback › Player](../administration/playback.md#flash-movies)): they
  are then only downloaded.

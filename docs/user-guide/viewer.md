# Viewer

Clicking a file in a listing opens it full screen over the page: pictures as they are (HEIC photos and camera RAW
files through a JPEG that SFE makes: [Picture formats](picture-formats.md)), videos in SFE's own
[player](video-player.md), audio files in its [audio player](video-player.md#audio-files), [text files](text-files.md) with their lines numbered and their code highlighted, and
[Flash movies](#flash-movies) played as Flash Player did, and [archives](archives.md) (zip, 7z, rar, tar) as folders of
their own. [Office documents](#office-documents) show their pages, their sheets or their thumbnail, and
[3D models](#3d-models) can be turned and zoomed. Other files open in a new tab or download, as the browser chooses.

![A picture in the viewer](../images/viewer.png)

At the top left: the file's name, its position in the listing (`5 / 6`), resolution, size, date and duration, and its
tags. Hidden tags such as **Archived** are shown here too.

## Buttons and keys

The top right of the viewer holds a heart and five stars (see [Favourites and ratings](#favourites-and-ratings)), then
three buttons: **Tags**, **⋮** (more actions) and **×** (close).

| Button | Key | |
|---|---|---|
| ‹ / › at the sides | ← / →, mouse wheel down / up, a swipe | Previous / next file of the listing that the viewer shows, skipping the others (the wheel works anywhere but over the video controls and in a text) |
| Heart | H | Adds the file to your [favourites](browsing.md#favourites-and-ratings), or takes it out |
| Stars | 1 to 5, 0 | Gives the file that many stars, for everyone in the space; 0, or a click on the stars that it has, takes the rating away |
| Tags | T | The file's [tags](tags.md) |
| ⋮ | | The menu below |
| × | Esc, the phone's Back | Back to the listing, scrolled where you were (a click or a tap around the file leaves the viewer open) |

The **⋮** menu offers what applies to the file shown (Esc closes it). A right click on the picture, the video or the
audio player opens the same menu (documents keep their own right click, or the browser's menu). For a video or an audio
file, the [player's controls](video-player.md#its-menu) come first. Then come the entries of the viewer itself:

| Entry | Key | |
|---|---|---|
| Actual size / Fit to the screen | Z | Pictures larger than the screen: [100%](#actual-size) or whole again |
| Slideshow / Stop the slideshow | P | Shows the pictures of the listing one after another, starting from this one ([slideshow](#slideshow)) |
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

## Stacks

A RAW file and its JPEG, a Live Photo and the pictures of a burst show as one tile in the listings
([pairs and bursts](picture-formats.md#pairs-and-bursts-shown-as-one-tile)). The viewer shows the picture of the tile
first, and the arrows step over the whole stack once. Under the name, one button for each file of the stack shows its
type, such as **JPG**, **CR2** or **MOV**. Click a button to show that file. The button of the file shown is lit.

![The buttons of the files of a stack in the viewer](../images/viewer-stack.png)

## Favourites and ratings

![The heart and the stars in the viewer's top bar](../images/viewer-rating.png)

The heart in the top bar shows whether the file shown is in **My favourites**, your own
[favourites](browsing.md#favourites-and-ratings). Click the heart, or press H, to add the file to your favourites or
to take it out. The five stars show the rating of the file. A file has one rating, which everyone in the space sees.
Click a star, or press a key from 1 to 5, to give the file that many stars. Press 0, or click the last star that is
lit, to take the rating away. The keys work during a slideshow too.

On a narrow phone the stars don't fit in the bar: choose **Rating ▸** in the **⋮** menu instead. The heart and the H
key only show for the files of the library, when your account keeps favourites (right `account.favourites`). The
stars and the keys 0 to 5 change the rating when you have the right `files.rate`. Without that right, the stars of a
rated file are shown but you can't change them, and a file without a rating shows no stars.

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

## Slideshow

A slideshow shows the pictures of the listing one after another, in the viewer. To start it, press <kbd>P</kbd> or
choose **Slideshow** in the **⋮** menu. It starts with the picture shown. You can also start it from the menu of the
page itself (right-click an empty part of the listing): it then starts with the first picture of the folder or of the
search.

![A slideshow, paused, with its bar at the top](../images/viewer-slideshow.png)

Each picture stays on the screen for 5 seconds, then the next picture of the listing comes. After the last picture,
the slideshow starts again with the first one. The slideshow skips audio files and documents. It also skips videos,
unless you turn videos on. While the slideshow plays, SFE asks the browser to keep the screen on.

A small bar at the top controls the slideshow. It hides while the slideshow plays, and it comes back when you move the
mouse, press a key or tap the picture.

| Button | Key | |
|---|---|---|
| ‹ / › | ← / → | Shows the previous or the next picture at once. The time of the next picture starts again. |
| ❚❚ / ▶ | Space | Pauses the slideshow, or plays it on. A click or a tap on the picture does the same. |
| 3 s, 5 s, 10 s, 20 s | | Sets how long each picture stays on the screen. This browser keeps your choice. |
| Shuffle | | Shows the pictures in a random order. This browser keeps your choice. |
| Videos | | Plays the videos too. Each video plays to its end, then the slideshow goes on. This browser keeps your choice. |
| Full screen | | Shows the slideshow on the whole screen. <kbd>Esc</kbd> leaves the full screen. |
| × | Esc, P | Stops the slideshow. The viewer stays open on the picture shown. |

- A swipe, or the ‹ and › at the sides of the viewer, also show another file. The slideshow goes on from that file.
- SFE loads a long folder or a search a part at a time. In order, the slideshow loads the next part when it reaches
  the end of what is loaded. In shuffle, it picks from the pictures that are loaded so far, so a picture further down
  a long folder can only come after you have scrolled to it. <kbd>←</kbd> goes back through the pictures shown.
- The pictures fade into each other. If your system asks for less motion, they change without fading.
- An iPhone has no full screen for a slideshow, so the button isn't there.

## Office documents

SFE shows office documents in three ways.

- **Word documents** (`.docx`, `.docm`) open in the viewer as their pages look. Your browser reads the document
  itself, so nothing is sent to another site. SFE doesn't show the fonts that a document carries, and it never shows
  the parts of a document that could run or load something from the internet. A link in the document opens in a new
  tab when you click it. A document larger than 50 MB isn't shown: download it instead.
- **Spreadsheets** (`.xlsx`, `.xlsm`, `.xlsb`, `.xls`, `.ods`) open in the viewer as tables, one for each sheet. The
  tabs above the table take you from one sheet to another. SFE shows the values that the spreadsheet's program saved
  when the file was last saved. It doesn't calculate the formulas, and it doesn't show pictures, charts, colours or
  hidden sheets. A link in a cell opens in a new tab when it leads to a web page or an email address. Your browser
  reads the file itself, so nothing is sent to another site.
- **Presentations and OpenDocument texts** (`.pptx`, `.pptm`, `.odt`, `.odp`) show the small picture of their first
  page that their program saved in them. To read the whole document, download it and open it in its program.

![A Word document in the viewer](../images/viewer-word.png)

![A spreadsheet in the viewer, with a tab for each of its sheets](../images/viewer-spreadsheet.png)

A large spreadsheet is shown in part. SFE shows at most the first 1,000 rows and the first 100 columns of a sheet,
and at most the first 50 sheets. Below the table, a sentence says how many rows, columns or sheets SFE leaves out. A
spreadsheet larger than 20 MB isn't shown at all, and a spreadsheet protected by a password can't be shown. Download
these spreadsheets and open them in their program.

![Office documents in a listing, each shown by its thumbnail](../images/office-thumbnails.png)

The listings show the same small picture as the tile of the document, when the document holds one. LibreOffice
always saves this picture. PowerPoint saves it in presentations, but Word and Excel save it only when you turn on
**Save Thumbnail** (or **Save preview picture**) in the program. A document without this picture shows its file
icon. SFE needs [ffmpeg](../administration/thumbnails.md) to make these thumbnails, as for photos. SFE reads at most
4 MB of the picture, so a damaged document, or one made to harm, can't make the server read more.

## Design files

SFE shows a picture of the files that design programs save, in the listings and in the viewer. It never changes the
files, and it doesn't show their layers.

| Format | Extensions | What SFE shows |
|---|---|---|
| Photoshop | `.psd`, `.psb` | The picture of the whole document, as Photoshop saved it. A document that was saved without **Maximize compatibility** has no such picture, so SFE shows the small preview that Photoshop saved instead |
| Illustrator | `.ai` | The small preview that Illustrator saved in the file |
| EPS | `.eps`, `.epsf` | The preview that the program saved in the file: a TIFF picture, or the small preview of Photoshop and Illustrator |
| SVG | `.svg` | A thumbnail of the drawing in the listings. The viewer still shows an SVG drawing as text |

![Design files in a listing, each shown by its picture](../images/design-files.png)

- SFE needs [ffmpeg](../administration/thumbnails.md) to make these pictures, as for photos.
- A Photoshop document larger than 4096 pixels on one side is shown at 4096 pixels. SFE reads only the rows that it
  needs for that size. SFE shows documents in RGB, CMYK, grayscale and indexed colours, with 8 or 16 bits for each
  colour. It doesn't use the document's colour profile, so CMYK colours can look a little different from Photoshop.
  For other documents, SFE shows the small preview that Photoshop saved in them.
- An EPS or Illustrator file without a preview shows its file icon. SFE never runs the PostScript of a file to draw
  it.
- SVG thumbnails need an ffmpeg that can draw SVG (its `librsvg` part). The ffmpeg of the Docker image and of most
  Linux distributions can, but many ffmpeg downloads for Windows can't. Without it, SVG files show their file icon.
  Before ffmpeg draws a drawing, SFE removes everything in it that could run or load something: scripts, links to
  other files and to other sites, and style sheets that load others. A drawing larger than 8 MB gets no thumbnail.
- Files of connections show their file icon, because SFE makes no pictures of them.

## 3D models

3D models open in the viewer, where you can look at them from every side. SFE shows glTF models (`.gltf` and
`.glb`), STL files (`.stl`), which 3D printers use, and OBJ files (`.obj`).

![A 3D model in the viewer](../images/viewer-model.png)

- Drag the model to turn it. On a touch screen, drag it with one finger.
- Scroll the mouse wheel, or pinch with two fingers, to zoom in and out.
- Drag with the right mouse button, or with two fingers, to move the model.
- The button at the top left shows the whole model again, as it was when it opened.

The bar at the bottom says what kind of model it is and how many triangles it has.

A `.gltf` model often keeps its data and its pictures in other files, next to it. SFE loads these files only when they
are in the same folder as the model, or in a folder inside it, and only when you are allowed to open them. SFE never
loads a file from another site, so a model that needs one isn't shown. A `.glb` model holds everything in one file.

Some things aren't shown. STL and OBJ models usually show in a plain grey, because SFE doesn't read the materials
of an OBJ model (its `.mtl` file). SFE doesn't play animations, and it can't read glTF models that are compressed
with Draco, meshopt or KTX2. A model larger than 64 MB isn't shown, and neither is a glTF model whose other files are
larger than 128 MB together. Download these models and open them in a 3D program. The listings show these files with
their file icon: SFE makes no thumbnails of 3D models.

## Comic books

Comic books open in the viewer as a reader, page by page. SFE reads CBZ, CB7, CBR and CBT files (`.cbz`, `.cb7`,
`.cbr`, `.cbt`), which are archives of pictures. A folder of pictures can be read as a comic book too: open the
folder's menu (right click, or ⋮) and choose **Read as a comic**. The folder then opens on a page of its own.

![A comic book in the viewer, two pages side by side](../images/viewer-comic.png)

The pages come in the order of their names, and SFE reads the numbers in the names as numbers, so `Page 2` comes
before `Page 10`. When the pages are in folders, such as one folder for each chapter, SFE reads the folders in the
same order. The files in a comic book that aren't pictures, such as `ComicInfo.xml`, are left out.

The bar at the top has these choices, and this browser keeps them for the next comic books:

| Choice | |
|---|---|
| **One page**, **Two pages**, **Scroll** | Shows one page at a time, two pages side by side as in a printed book, or all the pages one under the other. With two pages, the cover is shown alone, and so is a page that is wider than it is tall, because such a page is usually two pages drawn as one picture. |
| **Fit width**, **Fit height**, **Original size** | Makes the pages as wide as the window, as tall as the window, or shows them at the size of their pictures. |
| **Right to left** | Reads the pages from right to left, as manga are read. With two pages, the first page is then on the right. |

To turn the pages:

- Press <kbd>→</kbd> or <kbd>←</kbd>. When you read right to left, <kbd>←</kbd> goes to the next page.
- Press <kbd>Space</kbd> or <kbd>Page Down</kbd>. If the page is taller than the window, these keys scroll down first,
  then they turn the page. <kbd>Home</kbd> and <kbd>End</kbd> go to the first and the last page.
- Click or tap the left or the right third of the page. The middle third does nothing, so that you can scroll.
- On a phone, swipe sideways.
- Turn the mouse wheel when the page can't scroll any further.
- Type a page number in the box of the bar and press <kbd>Enter</kbd>.

SFE loads the next pages while you read, so they show at once when you turn to them.

A comic book opens at the page where you stopped reading it, as a PDF does (see
[Where you stopped reading](text-files.md#where-you-stopped-reading)). It counts as read when you reach its last page.
A folder that you read as a comic book opens where you stopped in this browser only.

In the listings, a comic book shows its first page as its picture. SFE needs [ffmpeg](../administration/thumbnails.md)
to make this picture, as for photos.

Some comic books can't be read here. SFE can't list the pages of a comic book whose list of files is protected by a
password. For a comic book whose pictures are protected by a password, choose **Open as archive**, type the password,
and open its pictures one by one. SFE shows at most 10,000 pages of a comic book or a folder. The files of connections
aren't read as comic books. Download them instead.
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

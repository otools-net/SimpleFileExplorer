# Picture editor

**Edit picture…** in the viewer's **⋮** menu (or the E key), or in a picture's
[item menu](managing-files.md#the-item-menu) (right click), opens a picture in the editor, for accounts with the right
`files.edit`. The result is saved over the original (**Save**), or as a new file, the original left as it is
(**Save a copy**, the main button).

![The picture editor](../images/image-editor.png)

## The editor's parts

The editor is laid out as most photo editors are:

- The **title bar** shows the picture's name and its size before and after the edits (`2400 × 1600 → 2400 × 1350`).
  It also holds **Undo** and **Redo**, the saves and **×** (close).
- The **options bar** under it shows what the tool in use offers.
- The **tools** are in a column at the left. On a phone they are a row at the bottom of the screen, under their
  options. When you turn the phone sideways, the tools are in two columns at the left.
- The **status bar** at the bottom shows the zoom and says where a copy is saved. A phone doesn't show the status
  bar: you zoom with two fingers, and the hint and the message of **Save a copy** say where the copy goes.

![The picture editor on a phone](../images/image-editor-phone.png)

The picture fits the window at first. Use **−** and **+** in the status bar (or the − and + keys), or Ctrl and the
mouse wheel, to zoom in and out. On a touch screen, spread two fingers on the picture. A picture larger than the
window scrolls. **Fit** (or the 0 key) makes the whole picture fit the window again.

## Cropping

**Crop** is the editor's first tool:

- drag the frame's sides and corners, drag inside it to move it, drag outside it to draw a new one, or type its
  position and size in pixels (Left, Top, Width, Height);
- the ratio button (**Free** at first) lists the shapes that the frame can keep: Free, Original (the picture's own),
  Square (1:1), 4:3, 3:2, 5:4, 7:5, 16:9, 16:10 and 21:9, each also in portrait (3:4, 2:3, 4:5, 5:7, 9:16, 10:16,
  9:21). Picking one gives the largest frame of that shape around the current frame's centre;
- the **Portrait** / **Landscape** button (or X) turns the chosen ratio the other way round.

![The shapes that the crop frame can keep](../images/image-editor-ratios.png)

![Cropping to 16:9](../images/image-editor-crop.png)

| Button | Key | |
|---|---|---|
| **Apply** | Enter | Crops and lets you go on |
| **Undo** | Ctrl+Z | Takes the last edit back. Its hint names the edit |
| **Redo** | Ctrl+Y or Ctrl+Shift+Z | Makes again the edit that Undo took back, until you make a new edit |
| −, +, **Fit** | −, +, 0 | Zooms out, zooms in, or fits the picture to the window |
| **Delete** (select tool) | Delete | Takes the selected shape or text out of the picture |
| **Save a copy** | Ctrl+S | Saves the result as a new file. It asks where (see below); Ctrl+S saves where the last copy went |
| **Save** | Ctrl+Shift+S | Saves the result over the original (when you may: see below) |
| × | Esc | Closes the editor |

## Rotating and flipping

**Rotate and flip** (the R key) turns the picture a quarter turn to the left or to the right, or mirrors it from left
to right or from top to bottom. Each button changes the picture at once, and **Undo** takes each change back on its
own. Crop after turning: the crop frame is in the turned picture.

![A picture turned a quarter to the right](../images/image-editor-rotate.png)

A JPEG picture is encoded again when it is saved, as for every edit: the editor doesn't turn the picture without
re-encoding it, as some photo tools can.

## Drawing

Five tools draw on the picture. Drag on the picture to draw, with the mouse, a pen or a finger:

| Tool | Key | |
|---|---|---|
| **Pen** | P | Draws freely, where the pointer goes. The line is smoothed |
| **Line** | L | Draws a straight line. Hold Shift to keep it at a multiple of 45° |
| **Arrow** | A | Draws an arrow from where you start to where it points. Hold Shift to keep it straight |
| **Rectangle** | B | Draws a rectangle. Hold Shift to draw a square |
| **Ellipse** | O | Draws an ellipse. Hold Shift to draw a circle |

The options bar sets the **colour** (eight swatches, or any other colour from the last button), the **line width**
(four widths, from thin to very thick) and, for rectangles and ellipses, **Fill**. A width is the same share of the
picture's size on any picture, so a line looks as thick on a small screenshot as on a large photo. The browser
remembers these choices for the next time. Each shape is one edit: **Undo** takes it back.

![An arrow and a box drawn on a picture](../images/image-editor-draw.png)

## Writing text

**Text** (the T key) writes on the picture. Click or tap where the text should start: a box opens there, and what you
type shows in the picture's scale, colour and size. Enter starts a new line. To place the text, press Ctrl+Enter, or
click elsewhere on the picture, which also starts the next text there. Esc drops the text being typed. While you type
in the box, the editor's keys (T, C and the others) are letters.

The options bar sets the **colour**, shared with the drawing tools, the **size** of the letters (four sizes, a share
of the picture's size, like the line widths) and **Background**: a box behind the text, white behind dark text and
black behind light text, so that the text can be read on any picture. Background is on at first.

![A text being written on a picture](../images/image-editor-text.png)

## Changing what you drew

**Select** (the V key) picks a shape or a text that you drew since the last crop, turn or flip. Click or tap it: a
dashed box shows around it. A crop, a turn or a flip makes what was drawn before it part of the picture, so it can't
be selected any more.

- Drag it to move it.
- Drag one of its round handles to reshape it: the ends of a line or an arrow, two corners of a rectangle or an
  ellipse. A pen stroke and a text have no handles: they only move.
- Pick another colour, width or size in the options bar to change it.
- Double-click a text to change what it says, in the text box. Esc leaves it as it was, and an empty box deletes it.
- **Delete** in the options bar, or the Delete key, takes it out of the picture.

Each change is one step that **Undo** takes back, and its hint names it ("Undo: Arrow moved").

![An arrow selected, with its handles](../images/image-editor-select.png)

## Saving over the original

**Save** is there for those who may replace the picture: as for [text files](editing-text.md), the rights to delete it
and to create files in its folder (`files.delete`, or `files.deletePermanently` in a space that always deletes for
good, and `files.createFiles`), with `files.edit` there too. Otherwise **Save a copy** is all there is.

- The version before goes to the [trash](managing-files.md), once per opening of the editor, so it can be restored
  from the picture's **Previous versions…** ([Previous versions](managing-files.md#previous-versions)); not in a space
  that always deletes for good. The picture keeps its tags.
- Only JPEG, PNG and WebP pictures, the formats the editor writes; others (GIF, BMP...) are saved as copies.
- If the picture was changed elsewhere since the editor opened it, you are asked before it is saved over.
- The listing and the viewer show the new picture at once, and the index has its new size.

## Where the copy goes

**Save a copy** asks where the new file goes:

- **In the folder for edited pictures**, under the original's own folders (`Photos/2024/beach.jpg` becomes
  `Edited/Photos/2024/beach.jpg`). The folder is set in [Picture editor](../administration/picture-editor.md)
  (`Edited` by default).
- **Next to the original**, as `beach (edited).jpg`.

The place you chose last comes first, and the browser remembers it: Ctrl+S saves there without asking. A place where
you may not add files is greyed out, and its hint says why. When the folder for edited pictures is empty in the
settings, or when the picture is already in that folder, there is only one place and the editor doesn't ask.

A name that is taken gets ` (2)`, ` (3)`... added. The new file is added to the index at once, so search finds it
straight away.

## Good to know

- The browser does the editing: JPEG, PNG and WebP pictures keep their format (JPEG and WebP at the configured
  quality, 92 by default), other formats are saved as PNG.
- The saved picture keeps no metadata of the original (EXIF date, camera, location); a photo's orientation is applied
  to its pixels.
- A browser can only edit pictures it can show, and phones may refuse very large ones.
- The editor needs the browser to let the page read the pictures it draws. Firefox refuses when its
  `privacy.resistFingerprinting` setting is on: the editor then doesn't open and a message says why. Firefox asks for
  the permission with a picture icon in the address bar: allow it, then open the editor again.
- Saves are limited to 200 MB; behind IIS, its own request limit (30 MB by default) applies first.

# Picture formats

SFE shows the pictures that browsers can show by themselves: JPEG, PNG, GIF, WebP, AVIF and BMP. It also shows two
kinds of pictures that most browsers can't show. For these, SFE makes a JPEG of its own and shows that JPEG instead.

| Format | Extensions | What SFE shows |
|---|---|---|
| HEIC / HEIF | `.heic`, `.heif`, `.hif` | The photo itself, decoded by ffmpeg on the server. iPhones and many Android phones take their photos in this format |
| Camera RAW | `.cr2`, `.cr3` (Canon), `.nef` (Nikon), `.arw` (Sony), `.dng` (Adobe DNG), `.raf` (Fujifilm) | The full-size JPEG preview that the camera stored in the RAW file |
| TIFF | `.tif`, `.tiff` | The thumbnail, because most browsers can't show TIFF files |

The listings show the thumbnails of these files, and the [viewer](viewer.md) shows the JPEG that SFE made. The file
itself never changes. **Download** and **Open in new tab** still give you the original file.

## HEIC pictures

- SFE needs [ffmpeg](../administration/thumbnails.md) to show HEIC pictures. Without ffmpeg, a HEIC picture shows its
  file icon only.
- Phones store a large photo as a grid of small tiles. SFE puts the tiles together and turns the photo the way the
  phone recorded it, so this works with every version of ffmpeg.
- A HEIC picture larger than 4096 pixels on one side is shown at 4096 pixels. Zooming in the viewer can't show more
  detail than that.
- A HEIC file whose picture is coded in another way than HEVC (rare) is given to ffmpeg as it is. Versions 7.1 and
  later of ffmpeg may show it.

## Camera RAW files

- SFE doesn't develop the RAW data. It shows the JPEG preview that the camera made when you took the photo, so the
  picture looks as it did on the camera's screen. It doesn't need ffmpeg in the viewer.
- A RAW file shows a small **RAW** mark on its tile and next to its name in the viewer.
- The preview is turned the way the camera was held.
- A RAW file without a JPEG preview (some converters write none) shows its file icon only.
- The [picture editor](picture-editor.md) doesn't open HEIC and RAW files.

## Pairs and bursts shown as one tile

Cameras and phones often save one photo as several files. SFE shows these files as one tile, with a stack mark that
says how many files the tile stands for:

![A RAW file and its JPEG, and a Live Photo, each shown as one tile with a stack mark](../images/picture-stacks.png)

| What | Files | The tile shows |
|---|---|---|
| RAW + JPEG | A RAW file and a JPEG or HEIC file with the same name, such as `IMG_0001.CR2` and `IMG_0001.JPG` | The JPEG (or the HEIC picture) |
| Live Photo | A HEIC or JPEG picture and a `.mov` video with the same name, such as `IMG_0002.HEIC` and `IMG_0002.MOV` | The picture. When you rest the mouse on the tile, or hold it with a finger, the video plays without sound |
| Burst | Pictures whose names contain `BURST` and a number, as some phones name the photos of a burst | The picture whose name contains `COVER`, or else the first picture |

- SFE compares only the names of the files. The files must be in the same folder, and the case of the letters
  doesn't matter. A `.mov` video that lasts longer than 10 seconds is never part of a Live Photo.
- **What you do to the tile is done to all its files.** When you select, move, copy, download, share, tag, rename or
  delete the tile, SFE acts on every file of the stack. The hints of the item menu and the delete dialog name the
  files. Renaming a stack renames its files together, so that they keep the same name.
- In the [viewer](viewer.md#stacks), the arrows step over a stack once. Buttons under the name, such as **JPG** and
  **CR2**, show each file of the stack.
- SFE finds the stacks among the files that it has loaded. In a large folder, the two files of a pair can come in two
  different pages. The first file then shows on its own until the next page comes, and the tile stays where it was.
  When the files are sorted by size, the files of a pair are far apart, so they join only when both pages are loaded.
- Search results show stacks too, when the search finds every file of the stack. The [timeline](browsing.md#timeline)
  and the search in every place show every file on its own.
- The video of a Live Photo plays only when **Play animated images on hover** is on, as for animated images
  ([Thumbnails](../administration/thumbnails.md)). Each hover downloads the whole video.
- To show every file on its own, right-click an empty part of the listing (on a phone, tap **⋯** next to the folder's
  name) and choose **Group pairs and bursts**. Choose it again to group them again. This choice is kept in this
  browser only.

## Resolution and photo details

Scans read the size of HEIC and RAW pictures from the files themselves, without ffmpeg. The size is the size of the
picture as it is shown, turned the right way. The date taken, the camera and the place are read from these files as
from other photos ([photo details](browsing.md#photo-details)).

## Where the pictures are kept

SFE keeps the JPEGs that it made in the thumbnail cache folder (`pictures` in `Sfe:Thumbnails:CacheDirectory`), so it
makes each one only once. A JPEG is made again when its file changes, and it follows its file when the file is renamed,
moved, copied or deleted. When the JPEGs take more than 2 GB, SFE deletes the ones it made longest ago. SFE makes them
again when someone views those pictures.

## These formats on an existing install

New installs list these extensions as photos. An install that was upgraded gets them too, unless an administrator
changed the list of photo extensions in **Administration › Scanning › File types**. In that case, add `heic`, `heif`,
`hif`, `cr2`, `cr3`, `nef`, `arw`, `dng` and `raf` to **Photos** ([File types](../administration/scanning.md#file-types)).
The next scan then reads the size of these files.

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

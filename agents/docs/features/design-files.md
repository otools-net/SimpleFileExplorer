# Design files (PSD, PSB, AI, EPS, SVG)

Code: server `src/Sfe.Core/Pictures/Design/` (`DesignFormats`, `DesignPictures`; Photoshop: `PsdHeader`,
`PsdDocument`, `PsdRows`, `PsdComposite`, `PackBits`, `PhotoshopResources`; `EpsPreviews`, `XmpThumbnails`,
`StreamSearch`, `BigEndian`; SVG: `SvgCleaner`, `SvgReferences`, `SvgRoot`, `SvgDrawing`),
`PictureDecoding.Open`, `ThumbnailRenderer.HasThumbnail` / `CanRenderAsync`, `FfmpegDecoders`,
`ShownPictures.HasShownPicture`; client `formats/design/` (`design-files.ts`, `design-view.component.ts`),
`DESIGN_FORMAT` in `formats/formats.ts`, `PreviewsService.sources`. Samples: `tests/samples/formats/poster.psd`,
`gradient.psb`, `no-composite.psd`, `artwork.ai`, `logo.eps`, `photo.eps`, `drawing.svg` from
`agents/tools/samples/make-design.mjs` (imported by `make-formats.mjs`). Tests: `Pictures/Design/`
(`PhotoshopDocumentTests`, `DesignPreviewTests`, `SvgCleanerTests`, `DesignThumbnailRenderTests` (ffmpeg)),
`Viewers/FfmpegDecodersTests`, client `design-view.component.spec.ts`, `formats.spec.ts`,
`previews.service.spec.ts`, e2e `design.spec.ts`. Docs: `docs/user-guide/viewer.md#design-files`, screenshot
`design-files.png` (scene `design`). Epic step B7.6 (2026-12), built from the Adobe Photoshop File Formats
Specification, Adobe EPSF 3.0 (TN 5002), the XMP specification (`xmpGImg`), TIFF 6.0 and SVG 1.1; no other
project's code, no new dependency.

## What gets a picture

- Classified `File` (not images: the browser can't show them), so no setting, no index change, no migration.
  `ThumbnailRenderer.HasThumbnail`: `File` with an office or design extension; an install that lists `svg` as an image
  goes through the same cleaned path (`PictureDecoding.Open` picks by extension), never ffmpeg's own SVG reader on the
  file.
- Thumbnails through the usual cache and its `no-store`; the viewer's picture (`api/v1/pictures`, 4096 px,
  `ShownPictures`) for PSD/PSB/AI/EPS (`DesignFormats.HasShownPicture`), not SVG (the viewer keeps its text view).
  Before this step none of these files was thumbnailed (`GetAsync` returned before the cache): no cache entries to
  invalidate, no cache version bump.
- Connections: none (the client asks only in the library, `DESIGN_FORMAT` is left out of `PLACE_FORMATS`).

## Photoshop (PSD, PSB)

- Read: header (26 bytes; PSB = version 2, layer length 8 bytes, row counts 4 bytes; sizes ≤ 30 000 / 300 000),
  color mode data (the 768-byte palette of indexed documents), image resources (1036 thumbnail JPEG, 1057
  `hasRealMergedData`; others skipped by seeking, ≤ 4096 blocks), layers skipped by their length, then the image
  data. ≤ 64 MB read and 10 s to find it all (`BoundedReadStream`).
- Composite drawn when: 8 or 16 bits, mode grayscale/duotone (1 channel), indexed (palette), RGB (3), CMYK (4,
  stored inverted: R = C·K/255, no profile), compression 0 (raw) or 1 (PackBits), and 1057 doesn't say "no real
  composite" (Photoshop without **Maximize compatibility** writes a white one). Else the 1036 thumbnail (160 px), else
  nothing. 1033 (old BGR thumbnail), 32-bit, bitmap, Lab, multichannel and ZIP compression use the thumbnail.
- `PsdComposite` writes raw `gray`/`rgb24` to ffmpeg's stdin (`-f rawvideo -pix_fmt … -video_size WxH`): only the
  color channels (no alpha), 16-bit → high byte, sampled every `ceil(max(w,h)/4096)` rows and columns, and only the
  sampled rows are read (row offsets from the byte-count table, positional reads): a 300 000-px PSB reads ~4096 rows.
  PackBits rows longer than `rowBytes + rowBytes/128 + 2` refuse the file; a damaged row decodes as zeros, never
  past its buffer.
- ffmpeg's own `psd` decoder is not used: it needs the whole file as one packet on stdin and doesn't read PSB.

## Illustrator and EPS

- AI: the XMP thumbnail (`xmpGImg:image`, base64 JPEG, `&#xA;` entities skipped) found by its bytes in the first
  16 MB (element or attribute form, any prefix ending `GImg`); else EPS rules (old PostScript AI). ≤ 6 MB of base64;
  only a JPEG (FF D8) is given to ffmpeg.
- EPS: a DOS EPS binary header (C5 D0 D3 C6) → its TIFF section (≤ 64 MB, TIFF signature checked); else in the
  PostScript (≤ 16 MB looked through): `%BeginPhotoshop: <n>` hex comment lines → image resources → 1036
  thumbnail; else the XMP thumbnail. WMF previews and EPSI (`%%BeginPreview`) bitmaps are not read (no picture).
  The PostScript is never run.
- **Trap:** ffmpeg's image pipe readers without a parser (`tiff_pipe`, `svg_pipe`) cut stdin into 4 KB packets and
  decode none: SFE passes `-frame_size <bytes>` (exists in 6.1). JPEG has a parser and needs none.

## SVG

- No .NET rasteriser (none permissive and safe without native code); ffmpeg's `librsvg` decoder draws it, when the
  ffmpeg found has it (`FfmpegDecoders`, `ffmpeg -decoders` read once). The Docker image's ffmpeg 6.1 (Ubuntu, librsvg
  2.58) has it; gyan.dev's Windows "full" build doesn't: SVG then gets no thumbnail and **nothing is cached**
  (`CanRenderAsync` before the job), so a later ffmpeg with librsvg makes them. Checked by hand 2026-12-07 in the
  `sfe` Docker image with the cleaned sample (white, blue sea, red sun at 480×240).
- `SvgCleaner` (≤ 8 MB file): XmlReader with DTDs ignored (an entity of one makes the file refused), no resolver,
  comments and processing instructions dropped (`xml-stylesheet`); root `svg` in the SVG namespace; ≤ 50 000
  elements, depth 256, 5 000 `use`. Left out: `script`, `foreignObject`, `iframe`, `object`, `embed`, media,
  `canvas`, `handler`/`listener`, `font-face-uri`; `image`/`feImage` unless `#id` or `data:image/png|jpeg;base64`;
  attributes `on*`, `xml:base`, namespace declarations (the writer makes its own), any `href` but `#id` (and those
  pictures), any value with a `url()` not `url(#…)` or a backslash; `<style>` loses its `@import` rules and is dropped
  when the rest is unsafe.
- Drawn at the drawing's shape (viewBox, else width/height in px/pt/pc/mm/cm/in; aspect clamped 1:8–8:1), longer
  side 1024 (root `width`/`height` rewritten, a `viewBox` added from them when missing), on a white `rect` added first
  (JPEG has no alpha: black otherwise). ffmpeg: `-f svg_pipe -frame_size n -c:v librsvg -width W -height H
  -keep_ar 0 -i pipe:0` on stdin: there is no file for a relative reference to resolve against either.

## Left for later

- EPSI and WMF previews, the old 1033 thumbnail, Lab/multichannel/32-bit composites, color profiles.
- SVG in the viewer as a picture (it stays text; the browser could show it safely in an `<img>`).
- `.ai` in the PDF viewer (pdf.js reads PDF-compatible AI files).

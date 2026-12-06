# Office previews (thumbnails, Word documents in the viewer)

Code: server `src/Sfe.Core/Pictures/Office/` (`OfficeFormats`, `OfficeThumbnails`, `OfficeThumbnail`),
`PictureDecoding.Open`, `ThumbnailService.GetAsync` / `RenderSourceAsync`; client `formats/office/`
(`office-files.ts`, `word-view.component.ts`, `office-thumbnail-view.component.ts`, `rendered-document.ts`),
`WORD_FORMAT` / `OFFICE_FORMAT` in `formats/formats.ts`, `PreviewsService.sources`. Samples:
`tests/samples/formats/report.docx`, `budget.xlsx`, `letter.odt`, `budget.ods`, `slides.pptx` from
`agents/tools/samples/make-office.mjs` (imported by `make-formats.mjs`). Tests: `Pictures/OfficeThumbnailTests`,
`OfficeThumbnailRenderTests` (ffmpeg), client `rendered-document.spec.ts`, `word-view.component.spec.ts`,
`previews.service.spec.ts`, e2e `office.spec.ts`. Docs: `docs/user-guide/viewer.md#office-documents`. Epic step B7.4
(2026-12), built from ECMA-376 (OOXML packages) and ISO/IEC 26300 (OpenDocument).

## Thumbnails (server)

- Documents: OOXML `docx docm xlsx xlsm pptx pptm`, ODF `odt ods odp` (`OfficeFormats`; the client's
  `office-files.ts` keeps the same list). Classified `File` (no setting, no index change, no migration):
  `ThumbnailService.GetAsync` takes a `File` whose extension is one of them; `PictureDecoding.Open` gives the picture
  as ffmpeg's stdin input (`jpeg_pipe` / `png_pipe`), so it goes through the thumbnails' usual scale, cache, `no-store`
  and ffmpeg turns. The `pictures` route stays HEIC/RAW only (`ShownPictures` checks `IsConverted`).
- OOXML: the package relationship whose type ends `/metadata/thumbnail` in `_rels/.rels` (XmlReader, DTD prohibited,
  no resolver, ≤ 64 KB), else `docProps/thumbnail.jpeg`; ODF: `Thumbnails/thumbnail.png`. Names compared ignoring
  case. Only JPEG and PNG by their bytes: Word's EMF/WMF thumbnails give none.
- Bounds: the file must be a zip by its signature (`ArchiveFormats.Detect`), at most 10 000 central-directory entries
  read (`ArchiveReader.ReadEntries`, SFE's own reader), a thumbnail declared ≤ 4 MB read through
  `ArchiveReader.OpenEntry` (held to its declared size: a bomb declaring less throws `ArchiveException` one byte
  past it), encrypted entries skipped. Any `ArchiveException` = no thumbnail (cached empty, as a picture without one).
- Who writes one: LibreOffice always; PowerPoint usually; Word and Excel only with "Save Thumbnail". Connections:
  none (their thumbnails come from providers or media only; `PreviewsService` asks only in the library).

## Viewer (client)

- `WORD_FORMAT` (`docx docm`): `WordViewComponent` fetches the file (`FileSource.original`), `import('docx-preview')`
  (Apache-2.0, 0.4.1; its `jszip` is dual MIT/GPL-3.0: taken under MIT), `renderAsync` into **detached** elements with
  `useBase64URL` (pictures as `data:`, nothing fetched), `ignoreFonts`, `renderAltChunks: false` (embedded HTML),
  no comments or changes; then `sanitiseRendered` (drops script/iframe/object/embed/link/meta/base/form/media
  elements, `on*` attributes, `src`/`srcset`/`href`/`xlink:href`… not `data:image`/`blob:`/`#`, `url()` and
  `@import` outside the document in styles; links to http(s)/mailto open in a new tab with `noopener noreferrer`,
  others lose their `href`) before they enter the page. CSP (`SecurityHeaders.AppPolicy`) refuses remote pictures,
  fonts and styles anyway. Files over 50 MB are not read (a note says to download). Has its page (`page: true`).
- `OFFICE_FORMAT` (the others): `OfficeThumbnailViewComponent` shows the server's thumbnail, a sentence saying it is
  only the saved picture, and Download; without one, a sentence. Not offered on connections (`PLACE_FORMATS`).
- **Spreadsheets in the viewer (SheetJS CE) are left**: its package comes only as a tarball from SheetJS's CDN and
  this machine's npm refuses remote tarballs (`allow-remote=none`), so `xlsx/xlsm/ods` show their thumbnail like
  presentations. Adding it: the CDN tarball pinned, licence checked, a sheet view in a lazy chunk building a table from
  `sheet_to_json(..., { header: 1 })` (Angular escapes it: no HTML from the file), `sheetRows` bounded.
- `ApiTests.WebClientHasNoExternalResources` allows `schemas.openxmlformats.org` and `schemas.microsoft.com`:
  docx-preview compares those namespace/relationship identifiers, never fetches them.

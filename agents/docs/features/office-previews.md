# Office previews (thumbnails, Word documents and spreadsheets in the viewer)

Code: server `src/Sfe.Core/Pictures/Office/` (`OfficeFormats`, `OfficeThumbnails`, `OfficeThumbnail`),
`PictureDecoding.Open`, `ThumbnailService.GetAsync` / `RenderSourceAsync`; client `formats/office/`
(`office-files.ts`, `word-view.component.ts`, `spreadsheet-view.component.ts`, `spreadsheet-sheets.ts`,
`office-thumbnail-view.component.ts`, `rendered-document.ts`), `WORD_FORMAT` / `SPREADSHEET_FORMAT` / `OFFICE_FORMAT`
in `formats/formats.ts`, `PreviewsService.sources`; SheetJS vendored in `src/Sfe.Web/vendor/sheetjs/`. Samples:
`tests/samples/formats/report.docx`, `budget.xlsx`, `letter.odt`, `budget.ods`, `slides.pptx` from
`agents/tools/samples/make-office.mjs` (imported by `make-formats.mjs`). Tests: `Pictures/OfficeThumbnailTests`,
`OfficeThumbnailRenderTests` (ffmpeg), client `rendered-document.spec.ts`, `word-view.component.spec.ts`,
`spreadsheet-sheets.spec.ts`, `spreadsheet-view.component.spec.ts`, `previews.service.spec.ts`, e2e
`office.spec.ts`. Docs: `docs/user-guide/viewer.md#office-documents`. Epic steps B7.4 and B7.4b (2026-12), built
from ECMA-376 (OOXML packages) and ISO/IEC 26300 (OpenDocument).

## Thumbnails (server)

- Documents: OOXML `docx docm xlsx xlsm pptx pptm`, ODF `odt ods odp` (`OfficeFormats`; the client's
  `office-files.ts` keeps the same list). Classified `File` (no setting, no index change, no migration):
  `ThumbnailService.GetAsync` takes a `File` whose extension is one of them; `PictureDecoding.Open` gives the picture
  as ffmpeg's stdin input (`jpeg_pipe` / `png_pipe`), so it goes through the thumbnails' usual scale, cache, `no-store`
  and ffmpeg turns. The `pictures` route serves HEIC/RAW and design files ([design-files](design-files.md)), not
  office documents (`ShownPictures.HasShownPicture`).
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
- Word and spreadsheet views have `data-owns-keys` (2026-12-07): before, the viewer's wheel over a Word document's
  pages went to the next file instead of scrolling (`viewer-gestures.ts`); arrows scroll too, and Esc first leaves the
  view, then closes the viewer. `office.spec.ts` checks the wheel on both (not on touch projects).
- `OFFICE_FORMAT` (presentations, OpenDocument texts): `OfficeThumbnailViewComponent` shows the server's thumbnail,
  a sentence saying it is only the saved picture, and Download; without one, a sentence. Not offered on connections
  (`PLACE_FORMATS`).
- `ApiTests.WebClientHasNoExternalResources` allows `schemas.openxmlformats.org` and `schemas.microsoft.com`:
  docx-preview compares those namespace/relationship identifiers, never fetches them. SheetJS adds `openoffice.org`,
  `docs.oasis-open.org`, `purl.oclc.org`, `sheetjs.openxmlformats.org` (namespaces) and `sheetjs.com` (written into
  the files it makes).

## Spreadsheets in the viewer (SheetJS CE)

- `SPREADSHEET_FORMAT` (`xlsx xlsm xlsb xls ods`, `SPREADSHEET_EXTENSIONS`): `SpreadsheetViewComponent` fetches the
  file (`FileSource.original`, so connections too), `import('xlsx')` (lazy chunk, 500 kB raw / 135 kB gzipped),
  `readWorkbook` (`spreadsheet-sheets.ts`) turns it into rows of plain texts that Angular interpolates: nothing of the
  file becomes HTML (never `sheet_to_html`). `xls`/`xlsb` get no server thumbnail (`isOfficeDocument` asks only for
  `xlsx xlsm ods` among spreadsheets). CSV keeps the CSV view.
- Reading options (`READING`): `dense`, `cellFormula: false` (formulas neither read nor computed: the cached value,
  `cell.w`, else `format_cell`), `cellHTML`/`cellStyles`/`bookVBA`/`bookFiles`/`bookDeps` off, `sheetRows: 1000`
  (SheetJS stops reading a sheet there; `!fullref` keeps the full size, so the view says how many rows are left),
  `sheets: [0..49]`. Shown: ≤ 100 columns, ≤ 50 000 cells (a wide sheet shows fewer rows); hidden sheets left out
  unless all are. Files over 20 MB are not fetched (a note says to download). A password-protected file (SheetJS
  throws "…password…") gets its own sentence; "Unsupported ZIP encryption" is a damaged file, not a password.
- Links: a cell's hyperlink (`cell.l.Target`) only when http(s)/mailto (`followableLink`, shared with Word's
  sanitiser), `target=_blank rel="noopener noreferrer"`; places in the workbook (`#Sheet!A1`) and others are text.
  Not shown: merges, styles, column widths, pictures, charts, comments.
- A file that isn't a spreadsheet (a renamed text or HTML file) is read by SheetJS as CSV/HTML: shown as text cells,
  harmless. XLS in a codepage other than the default may show wrong letters (the codepage tables, `cpexcel`, are not
  bundled).
- Tabs are buttons with `aria-pressed` in a `role="group"` (no arrow-key tablist); the table's header row and row
  numbers are sticky.

### The vendored build (SheetJS CE 0.20.3, Apache-2.0)

- SheetJS publishes only on its own server (`cdn.sheetjs.com`, npm fetches a tarball address): this machine's npm
  refuses remote tarballs (`allow-remote=none`), so the **release tarball itself** is committed,
  `src/Sfe.Web/vendor/sheetjs/xlsx-0.20.3.tgz` (SHA-256 in its README, `integrity` in `package-lock.json`), with its
  `LICENSE` beside it; `package.json` has `"xlsx": "file:vendor/sheetjs/xlsx-0.20.3.tgz"`, so `npm ci` installs it
  offline into `node_modules/xlsx` like any package. `.gitattributes` keeps `src/Sfe.Web/vendor/**` byte for byte.
- A **folder** (`file:vendor/sheetjs` with `xlsx.mjs` and a package.json) was tried first: npm links it, the build
  resolves it outside `node_modules`, and Angular left it out of `3rdpartylicenses.txt` (an Apache-2.0 obligation).
  The tarball is extracted, and listed there.
- The Dockerfile copies `src/Sfe.Web/vendor/` before `npm ci`; `Sfe.Api.csproj` counts `vendor/**` among the client's
  sources.
- **Updating it**: the steps are in `src/Sfe.Web/vendor/sheetjs/README.md` (version list `cdn.sheetjs.com/xlsx.lst`,
  advisories, tarball, SHA-256, licence and bundled code checked, `npm install xlsx@file:vendor/sheetjs/xlsx-<v>.tgz`,
  tests, build, external-URL test). 0.20.3 has the fixes of CVE-2023-30533 (prototype pollution, 0.19.3) and
  CVE-2024-22363 (ReDoS, 0.20.2).

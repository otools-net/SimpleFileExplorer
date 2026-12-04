# Clean-room work: features seen in other projects

Code: none (a rule for any change). SFE is under the MIT licence (`LICENSE`): nothing may enter the repository that
would force another licence on it. Owner's rule, 2026-12-04.

## The rule

- **Code, texts, icons, styles, tests and file layouts are never copied** from a project whose licence is not
  MIT-compatible, nor translated line by line into C#/TypeScript. A feature seen there is rebuilt from its
  *behaviour* (what the user sees, documented formats and protocols), written from scratch.
- **Clean room** for those projects: the session that writes the code does not open their source. It works from a
  short functional description (what it does, inputs, outputs, limits), written in our own words in a plan or
  feature note, plus public specifications (RFCs, OPDS, WebDAV, EXIF, XMP, WebAuthn…) and our own code.
  An agent asked to implement such a feature is told not to read the other project's repository.
- **Permissive projects** (MIT, BSD, ISC, Apache-2.0, zlib): reading their code for ideas is fine; prefer writing
  our own. A copied piece (rare, small) keeps its copyright notice in the file and gets a line in
  `THIRD-PARTY-NOTICES` (Apache-2.0 also needs its `NOTICE` text, if any); say so in the commit.
- **Dependencies** (NuGet, npm, bundled files): MIT, BSD, ISC, Apache-2.0, zlib, MPL-2.0 (unchanged files) are
  fine. **GPL and AGPL never**. LGPL only with the owner's go, as a separate package used unchanged. Check the
  licence of the exact version added, and of its own dependencies when it bundles them.
- Data files follow the same rule (map tiles, city lists, ML models): check their licence (ODbL, CC BY need
  attribution in the app and docs; CC BY-NC, "research only" models are refused).

## Licences of the projects in the 2026-12 research

| Project | Licence | How to use it |
|---|---|---|
| copyparty | MIT | ideas and reading fine |
| FileBrowser Quantum (gtsteffaniak) | Apache-2.0 | ideas and reading fine |
| Spacedrive | Apache-2.0 | ideas and reading fine |
| Czkawka | MIT outside the apps; `czkawka_gui`, `krokiet` GPL-3.0 | read only the MIT parts (core); clean room for the rest |
| Immich, PhotoPrism, Stash, TagSpaces | AGPL-3.0 | **clean room**: behaviour and docs only |
| Nextcloud, Seafile server, Jellyfin, Navidrome, Komga, Kavita, Calibre-web, LibrePhotos, Piwigo, digiKam, dupeGuru, Double Commander | GPL/AGPL family | **clean room** |
| Everything, WizTree, Total Commander, Plex, Emby, Eagle, FileRun | closed source | behaviour only (there is no code to read) |

The research clones are in `<tmp>/sfe-research/` on the machine that made them; their licence files are at the top of
each clone. Libraries proposed in the research (MetadataExtractor, ATL.NET, PdfPig, Lucene.NET, MapLibre, three.js,
docx-preview, ONNX Runtime…) are checked when the step that adds them starts; SMBLibrary is LGPL-3.0 (owner's go
needed) and libheif LGPL-3.0 (ffmpeg, already used, is preferred).

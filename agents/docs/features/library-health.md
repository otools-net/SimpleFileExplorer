# Library health

Code: server `src/Sfe.Core/Search/` (`HealthFilter`, `HealthCheck`, `SearchHealthTerms`, `JunkNames`),
`src/Sfe.Core/Indexing/` (`FileHealthCheck`, `FileHealthFlags`, `DirectoryIndexer.Health.cs`), column
`FileEntry.HealthFlags`, `MediaSniffer.DetectStart`, `FileFingerprint.ComputeAsync(path, start, …)`; client
`src/app/health/` (`health-checks.ts`, `HealthPageComponent`, route `health`), `search-explain/search-health.ts`,
`styles/health.css`, the ⋮ menu entry. Tests: `HealthFlagTests`, `SearchCombinationTests.Health`,
`health-page.component.spec.ts`, `search-explain.spec.ts`, e2e `library-health.spec.ts`. User docs:
`docs/user-guide/library-health.md`, `docs/reference/search-syntax.md#library-health`. Epic step QW5 (2026-12),
built from behaviour only (Czkawka, dupeGuru, WizTree seen, no code read).

## Search terms

- `health:temp`, `health:badext`, `health:broken`, `health:name`: filters of `SearchQuery.AddFilter` (so `-` negates);
  an unknown word (`health:good`) is ignored, never a word search. One prefix for the family, in the `type:` /
  `fav:` style, rather than the plan's `name:temp` (a `name:` prefix would read as a name search).
- **Empty files have no term**: `s:=0` (or `s:0b`) finds them; `s:0` is "about 0 MB" (± 512 KB). The docs and the
  syntax summary say so.
- **Empty folders: no term.** Folders are rows of the index (`Directories`), but a search lists files only; and an
  excluded folder keeps its rows, hidden files aren't indexed, so "no rows below" doesn't mean empty on disk.
- `health:temp` is `LIKE` over `Name + Extension` (the concatenation: `.DS_Store` is Name `""` + Extension
  `.DS_Store`, `._x` too) against `JunkNames.Patterns`. **Trap:** scans skip hidden files and `Thumbs.db` /
  `desktop.ini` by default (`Scan:IgnoredFiles`, `ShowHiddenItems`; dotfiles are hidden on Linux), so those patterns
  only match when the settings let them in: texts promise `.tmp`, unfinished downloads, office lock files.
- `health:broken` reads **existing columns**, no flag: an image extension with `Width == 0`, a video or audio
  extension with `Duration == 0` (the scan tried and failed; null = not read, not broken). Works on old rows at once.
- `health:badext` / `health:name` read the flag bits (`ISearchableFile.HasHealthFlag`: `HealthFlags != null && (flags
  & bit) != 0`, so the negation includes unchecked rows). Connection files: never (`RemoteFile.HasHealthFlag` false);
  `health:temp` works on them (names only).

## The flags column

- `Files.HealthFlags` `int?` (migrations `FileHealthFlags`, SQL Server and PostgreSQL; SQLite adds it at start):
  bit 1 `ExtensionMismatch`, bit 2 `RefusedName`; null = not checked. No index (a bit test can't use one; the
  terms scan like `%word%` searches).
- Set in `DirectoryIndexer.CopyAsync` (scans, `IndexFilesAsync`, `RefreshFileAsync`). `IsComplete` is false while
  it is null, so the **next scan fills old rows** (no forced rescan); for an unchanged file it reads the first
  189 bytes (`MediaSniffer.StartLength`) of picture/video/audio files once, otherwise reuses the fingerprint's first
  megabyte (`ComputeAsync` copies its start). A read failure leaves it null (tried again). Empty files: name only.
- A rename or move of a file in SFE (`IndexRowMoves.MoveFileRowAsync`) sets it to null: the name changed.
- **Name rule:** `FileNames.Check(name, portable: true)` whatever the server and `Files:PortableNames` (the term is
  about copying elsewhere). Not expressible in SQL (control characters, device names before the first dot, UTF-8
  byte length), hence a flag. File names only, not folders.
- **Content rule** (`FileHealthCheck.Checked`): only extensions whose signatures `MediaSniffer` knows; pictures vs
  "video or audio" (one family: containers hold either; `.m4a` is `ftyp`). Strict ones count unknown bytes as a
  mismatch; `.mov`, `.mp3`, `.aac` only another family (QuickTime atoms the sniffer doesn't list, junk before MP3
  frames). `.ts` not checked (TypeScript). A PNG named `.jpg` is fine (still a picture). Files with a non-media
  extension holding media are not flagged (camera sidecars, `.thm`, RAW files would be false alarms).

## The page

- Lazy route `health` (own chunk), **Library health** in the ⋮ menu after Dashboard, for `library.browse` (the
  search's right: no new right, nothing new is done, deletes and renames keep theirs). Not a tab of Administration ›
  Duplicates & moves: that section needs `tracking.*`, and a browse-only account must reach the page; it links
  there for accounts with `tracking.duplicates`.
- Six searches of the whole library (`health-checks.ts`): temp, `s:=0`, broken, badext, name, `s:>=1gb` opened
  `sort=size&desc=1` ("biggest files"). Counts through `SearchCounts` (the search's capped count, `limit=1`, cached a
  minute), **one after the other** when the page opens (each may scan the index); never in listings.
- Selection → trash is the listing's own: a check opens its search, where selection, Delete and rename work as
  usual. No route was added (no OpenAPI change).
- About +2.4 kB raw to `main` (explanation texts, the menu entry) and +1.1 kB CSS; the page is its own chunk.

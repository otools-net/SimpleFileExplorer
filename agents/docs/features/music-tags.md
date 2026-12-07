# Music tags in the index

Code: `src/Sfe.Core/Indexing/Music/` (`MusicTagsReader`, `MusicTags`, `MusicTagsBuilder`, one class per format:
`Id3v2Tags`, `Id3v1Tags`, `Id3Genres`, `ApeTags`, `VorbisComments`, `FlacTags`, `OggTags`, `Mp4Tags`, `RiffTags`,
`AsfTags`, `TagBytes`; `MusicTagsColumns`, `MusicColumns`, `MusicTagsBackfill`, `MusicTagsTask`),
`DirectoryIndexer.Music.cs` (+ `ReadMetadata` in `.Details.cs`), `MediaDimensions.Music`, `Data/MusicTagsModel.cs`,
migration `MusicTags` (SQL Server and PostgreSQL), `Sfe.Api/MusicTagsWorker.cs`, `BackgroundTasks.DescribeMusicTags`; search `Search/MusicFilter`,
`MusicTerm`, `SearchMusicTerms`, `SortField.Artist`; client `files/properties/music-details.component.*`,
`player/audio-player.component.*` (title, byline), `media-session.ts`, `search-explain/search-music.ts`,
`tasks/tasks.ts`, `notifications/task-notices.ts`. Samples: `tests/samples/media/tags*` (`media.json`, ffmpeg
`-metadata`), the docs library's `Music/Evening walk.mp3` (tagged in `make-media.mjs`). Tests: `MusicTagsReaderTests`,
`MusicTagsScanTests`, `SearchCombinationTests.Music` (+ sort and negation rows in `.Terms`), `SearchSqlTests`,
`RemoteIndexSearchTests`, `search-music.spec.ts`, `audio-player.component.spec.ts`, e2e `music.spec.ts`,
`audio.spec.ts`. Docs: `docs/user-guide/video-player.md#music-tags`, `docs/reference/search-syntax.md#music-tags`,
`search.md` (sort), `managing-files.md#properties`, `docs/administration/background-tasks.md`, `docs/upgrading.md`.
Epic step C2.1 (2026-12), built from the ID3v2.2/2.3/2.4, ID3v1, APEv2, Vorbis comment, FLAC, Ogg (RFC 3533), ISO
BMFF/iTunes item list, RIFF INFO and ASF specifications; no code of Navidrome, Jellyfin or a tag library read.

## The reader: SFE's own (decided 2026-12-06)

- **No library.** ATL.NET (`z440.atl.core` 7.23.0, MIT) was looked at: it depends on `Ude.NetStandard` 1.2.0, a port
  of Mozilla's charset detector whose package says only "See license directory" (Mozilla's code is MPL 1.1 / GPL 2.0 /
  LGPL 2.1): not taken. TagLibSharp is LGPL. MetadataExtractor (already here) reads no ID3 frames, FLAC or Ogg.
  ffprobe costs a process per file (~75 ms on this machine, measured: hours for a large library) and ffmpeg is
  optional. The formats' tag blocks are small and public, so `MusicTagsReader` reads them itself, in process: a few
  reads of a few kilobytes per file.
- The format is told by the first bytes, not the extension: `ftyp` at 4 (MP4/M4A), `OggS`, `RIFF…WAVE`, ASF's header
  GUID, `fLaC`; anything else (MP3, AAC, APE, WavPack, Musepack) reads an ID3v2 tag at the start (then FLAC if
  `fLaC` follows it), an APE tag at the end (before an ID3v1 tag), then ID3v1. First value wins, in that order.
- **Bounds**: the photo details' `BoundedReadStream` (16 MB read, 10 s, `MaxBytes`, `Timeout`); seeking is free, so
  covers (APIC, PICTURE, `covr`, `WM/Picture`, APE binary items) are skipped by seeking, never read. A value is read
  only up to 64 KB (`TagBytes.MaxValueBytes`); an Ogg comment packet or FLAC comment block up to 1 MB (the texts before
  a long `METADATA_BLOCK_PICTURE` are kept); an ID3v2.2/2.3 tag unsynchronised as a whole up to 1 MB (it can't be
  walked by seeking). Each walk caps its count (frames, boxes, chunks, items). Any exception keeps what was read
  before it; only a file that can't be **opened** gives null (read again later).
- ID3v2: text frames `TIT2 TPE1 TPE2 TALB TRCK TPOS TDRC/TYER TCON` (and 2.2's three letters), encodings 0–3,
  per-frame flags (group, data length, unsynchronisation; compressed or encrypted frames skipped), the extended
  header. Genres "(17)", "17" and MP4's `gnre` become names (`Id3Genres`: ID3v1's 80 and Winamp's 68). Vorbis keys
  `TITLE ARTIST ALBUMARTIST/ALBUM ARTIST/ALBUM_ARTIST ALBUM TRACKNUMBER DISCNUMBER DATE/YEAR GENRE`. MP4 `©nam ©ART aART
  ©alb trkn disk ©day ©gen gnre` in `moov/udta/meta/ilst` or `moov/meta/ilst`. RIFF: an `id3 ` chunk first, then
  `LIST/INFO` (`INAM IART IPRD ITRK/IPRT ICRD IGNR`, UTF-8 when valid, else Latin-1). ASF: Content Description (title,
  author) and Extended Content Description (`WM/AlbumTitle`, `WM/AlbumArtist`, `WM/TrackNumber`, `WM/PartOfSet`,
  `WM/Year`, and ffmpeg's `date`, `WM/Genre`).
- Values: control characters dropped, cut at the first NUL (the first of several values), trimmed, at most 200
  characters (`MusicTagsBuilder.MaxTextLength`); track 1–9999 and disc 1–999 from the leading digits ("3/12"); year
  from the first four digits ("2004-05-01").
- Read for audio files only (`ItemKind.Audio`, the file types' list), never videos.

## Columns (`Files`)

- `TrackTitle`, `Artist`, `AlbumArtist`, `Album`, `Genre` (200, the four searched ones without case: `NOCASE` /
  `sfe_nocase`), `TrackNumber`, `DiscNumber`, `ReleaseYear` (`int`), `MusicTagsVersion` (`int`: the
  `MusicTagsReader.Version` that read the row, null = not read). Every value is a column (a few short texts per audio
  file, no blob): listings, the player and the properties need no read of the file.
- Indexes: `IX_Files_Artist` (the Artist sort, the value alone), `IX_Files_Extension_MusicTagsVersion_Id` (the task).
- Migration **`MusicTags`** on SQL Server and PostgreSQL; SQLite adds the nullable columns (with their collation) and
  the indexes at start (`DatabaseSchema`), tested by `AddsTheColumnsAndIndexesToAnExistingSqliteIndex`.
- `LibraryItem.Music` (`MusicTags`, null when not read or empty) comes with listings (`ItemIndexData.MarkFilesAsync`),
  search results (the search projection: every search's SQL reads the nine columns) and the properties and details
  (both through `AttachIndexDataAsync`). `MusicTags.IsEmpty` is internal: it stays out of the OpenAPI document.

## Scans and the task "Read music tags" (`BackgroundTaskKind.MusicTags`)

- As the photo details ([photo-details](photo-details.md#scans)): a scan reads a new or changed audio file, and a row
  it writes anyway whose tags are due (`DirectoryIndexer.ReadMetadata`); unchanged complete rows are not read, so the
  first scan after the update costs no more. `IndexFilesAsync` and `RefreshFileAsync` read them too.
- The task walks `IX_Files_Extension_MusicTagsVersion_Id` one audio extension and one due version at a time, 200 rows
  by id, writes each batch in one `SaveChanges`; resumable (read rows are no longer due). "N of M audio files read".
- `MusicTagsWorker` (one per space) starts it 3 minutes after the space starts (the photo details' worker waits 2)
  when any audio file is due. Raising `MusicTagsReader.Version` makes every audio file due again.
- The code of the task, the backfill and the worker repeats the photo details' (same shape): a shared base would be a
  refactoring of both, left for later.

## Search terms and the Artist sort

- Through `SearchQuery.AddFilter` (so `-` negates): `artist:` (`LIKE %text%` on `Artist` or `AlbumArtist`), `album:`,
  `genre:` (each `LIKE` guarded by `!= null`, else the negation misses NULL rows), `year:` (`1994`, `<2000`, `<=`,
  `>`, `>=`, `=`, `1990..1999`; four digits at most; a range ending before it starts is malformed). A malformed term
  is ignored, never a word. No index helps `%text%`, as with names.
- Connection files have no tags: `RemoteFile.MusicTag` false, `SortArtist` null, an Artist sort keeps the path order.
- **Artist sort** (`sort=artist`, search only, `SEARCH_SORTS`): two parts as Date taken, files with an artist by
  `Artist` (the column's collation) then path, then the rest by path. Cursor `{artist}/{path}` with the artist
  percent-escaped (`Uri.EscapeDataString`: "AC/DC" holds the `/` that ends the value), `/{path}` once in the second
  part. Albums kept in a folder each come out by artist, album, track (the path). A multi-column keyset (artist, album,
  disc, track) was not built: providers order NULLs differently and every page would need a four-column OR chain.
- Explanation `search-music.ts` mirrors `MusicFilter`; notes on where the tags come from and what an excluded term
  also finds. The tile shows the artist in its line when sorted by artist.

## Shown

- Audio player: the tag's title (else the file's name, which stays the hover title), a byline "artist — album" (the
  album's artist when there is no artist), and `MediaMetadata` title, artist and album for the lock screen. Read from
  `playbackOf` (the viewer's item): archive entries and shares show the name only.
- `sfe-music-details` in the properties sheet and the details panel (audio files): every tag the index has, "Album
  artist" only when it differs; "SFE has found no tags…" otherwise. Small, in the properties' and the panel's lazy
  chunks.
- Docs screenshots: scene `videos` (`audio-player.png`, `audio-player-phone.png`) shows the docs library's tagged MP3.

## Left for later

- C2.2 and C2.3 (done 2026-12-07) show the title and artist from `LibraryItem.Music`: the music player, its queue,
  playlists and the `#EXTINF` lines of saved playlists ([mini-player](mini-player.md), [playlists](playlists.md)).
- Cover art comes from the thumbnails ([audio-thumbnails](audio-thumbnails.md)), not from this reader.
- AIFF (`ID3 ` chunk), WavPack/Musepack files are read only through their ID3/APE tags; no `TXXX`/MusicBrainz ids,
  composer, comments or lyrics; several artists keep the first value.

# Playlists (M3U, M3U8)

Code: server `src/Sfe.Core/Files/Playlists/` (`PlaylistParser`, `PlaylistLocations`, `PlaylistLine`,
`PlaylistTarget`, `PlaylistTargetKind`), `Sfe.Api/Endpoints/Viewers/PlaylistEndpoints.cs` (+ `PlaylistEntryReader`,
`PlaylistServices`, `PlaylistContracts`); client `formats/playlist/` (`PlaylistViewComponent`, `playlist-files.ts`,
`playlist-texts.ts`, `playlist.models.ts`), `formats.ts` (`PLAYLIST_FORMAT`), `player/mini/playlist-text.ts`,
`save-playlist.dialog.*`, `PlayQueue.playPlaylist`, `styles/playlist-view.css`. Tests: `PlaylistParserTests`,
`PlaylistRouteTests`, `playlist-text.spec.ts`, e2e `mini-player.spec.ts`. User docs:
`docs/user-guide/video-player.md#playlists`. Epic step C2.3 (2026-12), from the M3U/M3U8 format as publicly
described. No new storage.

## Reading (`GET files/playlist?path=`)

- Right `files.view` at the playlist (403/404 as the text routes: `TextEndpoints.ResolveAsync`, made internal); only
  `.m3u`/`.m3u8` (400), ≤ 2 MB (413), decoded as the text viewer does (BOM, valid UTF-8, else windows-1252: old
  `.m3u` files are often Latin-1).
- Lines: blank and `#` lines skipped except `#EXTINF:seconds[ attrs],title` (title after the first comma outside
  quotes; -1 → no duration), which describes the next entry. ≤ 5000 entries (`truncated`).
- **Where an entry points** (`PlaylistLocations`, decided 2026-12-07):
  - relative: from the playlist's folder, `/` **or `\`** as separators (Windows-made playlists), `.`/`..` folded,
    never above the library's root, never into `.sfe`;
  - absolute (`/…`, `C:\…`, `\\server\…`) or `file:` URI: counts only when it is **this server's kind** of path and
    inside the space's root (`LibraryPaths.ToRelative`); a Windows path on a Linux server (or the reverse) was made
    on another computer → missing. No guessing by the end of the path (a suffix match would need a listing).
  - a scheme of two letters or more (`http:`, `https:`, `rtsp:`…) → `web`, never followed (fully local).
- Each entry: `found` (file there, not protected, `files.view` allowed → `item` as listings show it, index data
  attached in batches of 500), `missing` (anything else: not there, outside, **or not allowed**: a hidden file is told
  as missing, never as hidden), `web`. A few file checks per entry, never a folder listing.
- OpenAPI: `GetPlaylist`, `PlaylistView`, `PlaylistEntry` (baseline and C# client regenerated).

## Showing and playing

- `PLAYLIST_FORMAT` (priority 20 over text's 10, `page: true`, not for connections' files): the entries numbered,
  title from the tags, else `#EXTINF`, else the name, else the text; byline "Not found: <text>", a web address, "Not
  an audio file"; length from the index, else `#EXTINF`. **Play** / **Add to queue** / a click on a track (play from
  it). In the viewer, playing closes it (the bar shows); on its own page it stays.
- **Open as text** is offered for playlists (`formatOf(…, { asText })` returns the text format for them) to edit
  them; plain **Edit** isn't (the format doesn't edit).
- Item menu **Play the playlist** (`playPlaylist`) reads it and plays its audio files.

## Saving (Save as a playlist…, in the queue sheet)

- `playlistText(items, folder)`: `#EXTM3U`, then per track `#EXTINF:<seconds rounded, -1 unknown>,<artist - title
  | title | name without its ending>` and the path **relative to the playlist's folder** with `/` (`../Rock/x.mp3`),
  LF line ends, UTF-8 (`.m3u8` added to a name without `.m3u`/`.m3u8`).
- Written as an **upload** (`UploadQueue.add` with a `File` made in the browser): right `files.upload` at the folder
  (the dialog's folder browser checks `allows(files.upload)`; the server decides), a name taken is asked about in the
  uploads panel as for any upload. The panel lives in the listing page: saved from another page, the question waits
  until a listing shows it.
- The dialog starts in the folder listed (else the current track's folder); the button only shows when the session
  may upload somewhere (`config.can`).

# Video tracks and chapters

Code: server `src/Sfe.Core/Videos/` (`VideoTracksParser`, `VideoTrackReader`, `VideoTrackModels`,
`SidecarSubtitles`), routes `src/Sfe.Api/Endpoints/Videos/VideoEndpoints.cs`; client `src/app/player/tracks/`
(`PlayerTracks`, `SeekMarksComponent`, `track-texts.ts`, `track-names.ts`), `styles/video-player/seek-marks.css`.
Tests: `VideoTrackTests` (with `VideoTestBase`), `player-tracks.spec.ts`; sample
`tests/samples/media/tracks-4s-chapters.mkv` (two sound tracks, English subrip subtitles, two chapters; its SRT and
chapters are `data:` URLs in `media.json`). User docs: `docs/user-guide/video-player.md#chapters`. Epic step C3
(2026-12), built from ffmpeg's documentation and WebVTT / HTML media only.

## Reading a video's tracks

- **ffmpeg, not ffprobe**: SFE only finds `ffmpeg`; `ffmpeg -i` (`MediaDimensions.ProbeAsync`, ~50 ms) prints
  `Chapter #0:n: start S, end E` and `Stream #0:n(lang): Audio|Subtitle: codec …` lines, each followed by its
  `Metadata:` block with a `title`. `VideoTracksParser` reads them line by line: a `title` belongs to the last chapter
  or sound/subtitle stream seen (video, data and attachment streams reset it, so a font's title is no one's); the
  container's own title comes before any chapter and is dropped.
- A track's `index` counts the tracks **of its kind** from 0, as ffmpeg's `0:a:N` / `0:s:N` specifiers do (a cover
  picture or a data stream doesn't shift them). Transport streams print the stream id (`[0x1100]`) next to the
  language; the regex takes the id before or after the language. `und` = no language. `default` / `forced` come
  from `(default)` / `(forced)`.
- Bounds: 500 chapters, 32 tracks of each kind, 120 characters per title (`VideoTracksParser.Max…`).
- `text` subtitles: the formats ffmpeg turns into WebVTT (subrip, ass/ssa, webvtt, mov_text, …); pictures
  (`hdmv_pgs_subtitle`, `dvd_subtitle`, `dvb_subtitle`) are listed but not offered.
- `VideoTrackReader` keeps the last 256 videos in memory (full path → size, date, tracks); cleared when full, like
  `VideoStreamer`'s probes. Nothing in the database, nothing per folder. Without ffmpeg: `VideoTracks.None`; a
  timeout or locked file is not cached.

## Route

- `GET videos/tracks?path=` (`files.view` at the video; 404 for anything but a video file of the library) →
  `{ duration, chapters, audio, subtitles, subtitleFiles }`. `subtitleFiles`: `Film.vtt` / `Film.srt` beside
  `Film.mkv`, by `File.Exists` (and, on a disk that ignores case, the name as written on disk: an exact-name
  enumeration is one lookup on Windows), each kept only when the caller may view it. `Film.en.srt` is not found (it
  would need a listing of the folder).

## Subtitles taken out of the video (C3.3)

- `GET videos/subtitles?path=&track=N` (`files.view`, `text/vtt`, `private, no-cache` + the video's date): only a
  `text` track that `VideoTrackReader` lists. `SubtitleExtractor` runs `ffmpeg … -map 0:s:N -c:s webvtt -f webvtt
  pipe:1` into `{name}.tmp`, then moves it to
  `{CacheDirectory}/subtitles/{sharded thumbnail key}/{size}-{ticks}-{track}.vtt` (as trickplay's folder): a changed
  video gets other names, and writing a new version deletes the folder's files of other versions. A failure writes
  `….vtt.failed` (not tried again for that version). Not cleaned when a video is deleted (trickplay isn't either).
- Cue times count from the file's start time, as the conversions' frames do (neither uses `-copyts`): a file starting
  before 0 (AAC priming, −0.023 s in `tracks-4s-chapters.mkv` for Ubuntu's ffmpeg 6.1 and 8.0; 0 for the 2026
  Windows build) gets its cues that much later, in step with its converted stream. Not shifted back on purpose.
- It reads the whole video: 10 minutes at most, `FfmpegLimits.Subtitles` (2 runs for the whole server), and one run
  per file and track (`_running`; a player leaving doesn't stop it, the next one finds the file).
- Client: `SubtitleChoice` (options = text tracks, then `subtitleFiles`; "Subtitles off" first, the default) and
  `PlayerSubtitles`: `fetch` the text, parse it with media-captions (`import()`, the chunk the subtitles viewer has),
  and add `VTTCue`s to a track of SFE's own (`video.addTextTrack('subtitles')`, which survives `src` changes, unlike
  `<track>` elements). Cue times move by the conversion's offset (an effect on `playback().offset`). Cues are drawn by
  the browser (`video::cue` in `player.css`). Bitmap tracks (PGS, VobSub) are not offered: they'd need burning into
  the conversion.

## Player

- `PlayerTracks` is made in `VideoPlayerComponent`'s injection context; it asks after the first render, only for a
  file of the library (`playbackOf` set and `config.place()` null: not connections, archives, shares).
- Chapters on the seek bar: `sfe-seek-marks` over the track (`pointer-events: none`), each mark at `--at` (0–1)
  placed like the thumb's centre (`7px` inset, `10px` on coarse pointers). The preview names the chapter
  (`SeekPreviewElements.caption`). The **Chapters** button is an overflow item whose list opens in the app's
  `ContextMenu` (`PlayerTracks.toggleMenu`), so it works in full screen like the "⋯".
- **Sound tracks** (C3.2): `play?audio=N` (`StreamPlayQuery`) maps `0:a:N?` and copies the track when it is AAC
  (`VideoProbe.AudioCodecs`, every sound track's codec, ≤ 32; a number that isn't a track plays the first).
  `VideoStreamer.Arguments(input, StreamAsk(Start, Transcoded, Audio), probe, settings)`. The client's
  `PlayerTracks.audioToPlay` = the track picked, else the file's `default` one, else the first; null until the tracks
  are known (then the address carries no `audio`). Picking another track: `PlayerSource.changeAudio` asks the
  conversion again from where the video is, or switches the file to the conversion (a browser plays only the
  file's default track; `audioTracks` isn't in Chrome or Firefox). Offered only with a `VideoStream` (streaming on,
  `files.stream`) and more than one track. `playback` reads the track `untracked`: in `always` mode a pick would
  otherwise reset the linked signal to the start.
- Playback speed already existed (0.5×–2×, `PlayerSpeed`): C3 added nothing there.
- `video-player.component.ts` was at 399 lines: the speed button (`PlayerSpeed`) and the picture's click handlers
  (`PlayerGestures.click/doubleClick/contextMenu`) moved out first (refactoring commits).

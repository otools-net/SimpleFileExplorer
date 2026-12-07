# Audio thumbnails (cover, else waveform)

Code: `src/Sfe.Core/Thumbnails/AudioThumbnails.cs` (ffmpeg's arguments), `ThumbnailRenderer.RenderAudioAsync` /
`HasThumbnail`; client `PreviewsService.sources` / `shapeOf`. Sample: `tests/samples/media/cover.mp3` (`media.json`:
an ID3v2.3 APIC of `testsrc-160x120.jpg`). Tests: `Viewers/AudioThumbnailTests` (ffmpeg), client
`previews.service.spec.ts`, e2e `music.spec.ts` ("audio thumbnails"). Docs: `docs/user-guide/browsing.md`
(resolutions and durations section), `library-audio.png`. Epic step B7.7 (2026-12); the server part of media-tools
plan A.4 (the cover as thumbnail) comes with it.

- Audio files (`ItemKind.Audio`) get a thumbnail through the usual cache, jobs, `no-store` and folder exclusions; no
  setting, no migration (they had none before: `GetAsync` returned before the cache, so no cache entry to bump).
- Two ffmpeg runs at most, on the library input (`LibraryInputAsync`: file protocol and the demuxer whitelist):
  1. the cover: `-map 0:v:0` (ffmpeg shows ID3 APIC, FLAC/Vorbis pictures and MP4 `covr` as a video stream with the
     `attached_pic` disposition), scaled to the thumbnails' width at most; fails fast when there is none;
  2. else the waveform: `-filter_complex` with `aformat=channel_layouts=mono,showwavespic=s=W×(3W/5):scale=sqrt`
     (`0x8ab4f8`) overlaid on a `color` source (`0x1f2430`, W×W). A filter source isn't the refused `lavfi` demuxer.
     The waveform alone would be transparent, so black as JPEG: the ground is drawn.
- **Square on purpose:** most covers are square, and the client takes an audio tile as square before its thumbnail
  comes (`shapeOf`: learned, else the index's width/height, else 1 for audio). With a wide waveform, the music
  folder's rows re-packed as thumbnails arrived and an item menu opened meanwhile was detached (seen in e2e
  `mini-player.spec.ts`, "edits the queue").
- A waveform decodes the whole file (one hour of MP3: ~2 s on the dev machine). A `TimeoutException` on it is cached
  as "no thumbnail" (empty file, logged at information) so that each listing doesn't decode it again; it is tried
  again when the file changes. The cover run's failures are not cached by themselves (the waveform follows).
- A file ffmpeg can't read gets none, cached as such. Without ffmpeg, `features.thumbnails` is off and the client asks
  for nothing.
- Connections: none (the client asks only in the library). Left: the cover in the audio player, the mini player and
  Media Session's `artwork` (A.4's client part), a spectrogram (`showspectrumpic`, same shape of command).

# Sample files

Code: `tests/samples/` (`library/`, `media/`, `media.json`, `samples.lock.json`, `README.md`),
`agents/tools/samples/` (`update-samples.mjs`, `samples.mjs`), `tests/Sfe.Tests/Infrastructure/TestSamples.cs`,
`TestSamplesTests`, `agents/tools/docs-screenshots/run.mjs` (step `sample library`).

- **Files a test or a tool needs are committed, not made per run.** Pictures, audio, video, documents (EPUB, PDF,
  SWF…) go in `tests/samples/`: the backend tests' media in `media/` (listed in `media.json` with the ffmpeg arguments
  that make them), the docs screenshots' library in `library/` (made by `make-media.mjs`), the tests' 7z archives and zips .NET doesn't write in
  `archives/` (made by `agents/tools/samples/make-archives.mjs` with 7-Zip; `--sevenzip <path>`, else found on the
  PATH or in `C:/Program Files/7-Zip`; `TestSamples.ArchiveOf`). ffmpeg is asked for only when what it makes is out
  of date.
- Pictures and videos with known photo details (EXIF, GPS, XMP, IPTC, QuickTime keys) go in `photos/`, made by
  `agents/tools/samples/make-photos.mjs` from the specifications (no exiftool) out of two media of `media.json`; the lock's
  `photos.generator` covers the script and those two files' bytes (`TestSamples.PhotoOf`, `CopyPhotoTo`). ffmpeg can't
  write EXIF, and writes QuickTime keys in `moov/udta/meta`, where MetadataExtractor doesn't look: the script moves
  them to `moov/meta`.
- HEIC pictures and a DNG go in `formats/`, made by `agents/tools/samples/make-formats.mjs` (HEIF and TIFF containers
  written from the specifications around `media.json`'s libx265 HEVC pictures: ffmpeg can't write HEIF); the lock's
  `formats.generator` covers the script and its three media (`TestSamples.FormatOf`, `CopyFormatTo`).
- `webdav-recordings/` holds real WebDAV clients' request sequences, written by `sfe.sh --record`
  ([webdav-check](../../tools/webdav-check/README.md)) and replayed by `DavRecordedTests`; never by
  `update-samples.mjs`.
- `openapi/v1.json` is the baseline of the API's compatibility net, written by the test that reads it (its command
  in [api-versioning](api-versioning.md#the-compatibility-net)), never by `update-samples.mjs`.
- Files no tool here can make (RAR) come from another project's tests, unchanged, in `tests/samples/third-party/<project>/`
  with the licence, the pinned commit and a row per file in its README (`TestSamples.ThirdPartyOf`); the update tool
  never touches them. A test copies them
  (`TestSamples.CopyTo(name, destination)`: dated now, as a file just written) or reads them in place
  (`TestSamples.PathOf`), never into the samples folder.
- **Keep them up to date in the same commit:** a new sample, or a change to how one is made (`media.json`,
  `make-media.mjs`, `make-epub`/`make-pdf`/`make-swf.mjs`), runs `node agents/tools/samples/update-samples.mjs --ffmpeg
  <path>` and commits the files with `samples.lock.json`. `update-samples.mjs --check` tells what is out of date.
  Guards: `TestSamplesTests` (list and folder agree), `run.mjs` warns and makes the library itself while the lock's
  fingerprint differs.
- Small synthetic files written by the test itself (a header of a few bytes, a text, `TestLibrary.AddFile`'s padded
  files) stay in the test: they show what is tested. A sample is for what needs a program (ffmpeg, a browser) or
  takes time to make.
- Videos are re-encoded differently at each run (libvpx, libx264 threads): the tool keeps them unless forced
  (`--force <path or prefix>`), so updating doesn't churn the repository. Everything else made by the generators
  comes out byte-identical (checked 2026-10-25).
- Tests needing ffmpeg for SFE's own work (probe, trickplay, streaming) still need `SFE_TEST_FFMPEG` and stay
  inconclusive without it; the streaming tests check it before copying (`AddVideoAsync`).
- Size (2026-10-25): `library/` 14 MB, `media/` 6.4 MB (identical copies are stored once by git). `tests/` isn't in
  the Docker build context (`.dockerignore`) nor in the packages.
- `.gitignore` ignores `*.log` and other build names: `!tests/samples/**` keeps every sample (the docs library's
  `Photo backup.log` would be left out without it). `.gitattributes` marks them `-text` (byte for byte).
- `update-samples.mjs --sevenzip` remakes every archive when `make-archives.mjs` changes, the encrypted ones with new
  random salts: `git checkout` those (the lock holds the generator's fingerprint, not the files) to keep only what the
  change added.

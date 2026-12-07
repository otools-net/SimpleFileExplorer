# The ffmpeg tests on the Docker image's system

The .NET tests that run ffmpeg (thumbnails, videos, HEIC and RAW, trickplay, streaming…), run on the Ubuntu of the
Docker image with the ffmpeg package the image installs: the image itself has no SDK, so this uses
`mcr.microsoft.com/dotnet/sdk:10.0-<distro>` plus `apt-get install ffmpeg`, the same package and version. Made for
H1 (the image's base system, [docker](../../docs/environment/docker.md#base-system-h1-2026-12-07)).

```sh
bash agents/tools/image-ffmpeg-tests/run.sh                    # Git Bash; Docker Desktop started first
SFE_TEST_DISTRO=noble bash agents/tools/image-ffmpeg-tests/run.sh   # another Ubuntu, to compare
SFE_TEST_FILTER='FullyQualifiedName~ShownPictureTests' bash agents/tools/image-ffmpeg-tests/run.sh
```

- The distribution comes from the `FROM …runtime-deps:10.0-<distro>` line of the `Dockerfile` (`SFE_TEST_DISTRO`
  overrides it); the test image is `sfe-ffmpeg-tests:<distro>` (`SFE_TEST_IMAGE` overrides it).
- The checkout goes in through `tar` (no `.git`, `bin`, `obj`, `node_modules`, `wwwroot`); the tests run as the
  image's `app` user. NuGet's packages stay in the volume `sfe-ffmpeg-tests-nuget`.
- Default filter: every test class that runs ffmpeg (the list in `run.sh`), 214 tests, about 4 minutes with the
  restore, 10 s for the tests themselves.
- First run (2026-12-07), the same on Ubuntu 26.04 (ffmpeg 8.0.1) and 24.04 (6.1.1): 210 passed, 3 inconclusive
  (no librsvg, the trickplay sheet held open on Linux, ffmpeg's own HEIF grid reader), 1 failed:
  `ATextTrackComesAsWebVttAndIsKeptUntilTheVideoChanges` (Ubuntu's ffmpeg puts the cues 23 ms later: see the
  [docker](../../docs/environment/docker.md#base-system-h1-2026-12-07) note); the test takes it since 2026-12-07.
- Afterwards: `docker image rm sfe-ffmpeg-tests:<distro> mcr.microsoft.com/dotnet/sdk:10.0-<distro>`,
  `docker volume rm sfe-ffmpeg-tests-nuget`.

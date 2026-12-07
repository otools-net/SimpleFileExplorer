#!/usr/bin/env bash
# The .NET tests that run ffmpeg, on the Docker image's distribution and with its ffmpeg (README.md): the .NET SDK
# image of the same Ubuntu, ffmpeg from the same package, a copy of this checkout, `dotnet test` with a filter.
#   bash agents/tools/image-ffmpeg-tests/run.sh            # Git Bash; Docker Desktop started first
#   SFE_TEST_FILTER='FullyQualifiedName~ShownPictureTests' bash agents/tools/image-ffmpeg-tests/run.sh
set -euo pipefail

repo="$(cd "$(dirname "$0")/../../.." && pwd)"
# The Dockerfile's runtime stage names the distribution: the SDK image of the same one.
distro="$(sed -n 's|^FROM mcr.microsoft.com/dotnet/runtime-deps:10.0-\([a-z]*\).*|\1|p' "$repo/Dockerfile" | tail -1)"
distro="${SFE_TEST_DISTRO:-${distro:-noble}}"
tag="${SFE_TEST_IMAGE:-sfe-ffmpeg-tests:$distro}"
classes=(ShownPictureTests HeifReaderTests ComicThumbnailRenderTests ComicCoverTests DesignThumbnailRenderTests
    DesignPreviewTests OfficeThumbnailRenderTests SimilarPictureTests SimilarVideoFinderTests SimilarVideoTests
    VideoMarkerTests VideoSubtitleTests VideoTrackTests AudioThumbnailTests FfmpegDecodersTests FfmpegInputTests
    ImageAnimationTests MediaResolutionTests MediaSnifferTests StreamingTests TrickplayTests ExposureCheckTests
    ConnectionPreviewFfmpegTests MusicTagsReaderTests)
default_filter="$(printf 'FullyQualifiedName~%s|' "${classes[@]}")"
filter="${SFE_TEST_FILTER:-${default_filter%|}}"

echo "[image-ffmpeg-tests] building $tag (sdk:10.0-$distro + the distribution's ffmpeg)"
docker build -q -t "$tag" - <<DOCKERFILE
FROM mcr.microsoft.com/dotnet/sdk:10.0-$distro
RUN apt-get update && apt-get install -y --no-install-recommends ffmpeg && rm -rf /var/lib/apt/lists/* \
    && mkdir -p /home/app/.nuget && chown app /home/app/.nuget
USER app
WORKDIR /home/app
DOCKERFILE

# The checkout goes in through tar (no build outputs, packages or history); NuGet's cache stays in a volume.
tar -C "$repo" -cf - --exclude=.git --exclude=node_modules --exclude=bin --exclude=obj --exclude=.angular \
    --exclude=src/Sfe.Api/wwwroot . |
    MSYS_NO_PATHCONV=1 docker run --rm -i -v sfe-ffmpeg-tests-nuget:/home/app/.nuget -e SFE_TEST_FILTER="$filter" \
        "$tag" bash -c '
        set -e
        mkdir -p src && tar -C src -xf - && cd src
        ffmpeg -hide_banner -version | head -1
        dotnet test tests/Sfe.Tests -p:SfeSkipWebClient=true --logger "console;verbosity=normal" \
            --filter "$SFE_TEST_FILTER"
        '

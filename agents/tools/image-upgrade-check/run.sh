#!/usr/bin/env bash
# An install made with one SFE image, then started with another on the same volumes (README.md): what the first one
# indexed, made and saved must still be there and still work.
#   SFE_UPGRADE_FROM=sfe:old SFE_UPGRADE_TO=sfe:new bash agents/tools/image-upgrade-check/run.sh [--keep]
# Git Bash, Docker Desktop started first; both images exist (docker build -t … from two checkouts).
set -uo pipefail

from="${SFE_UPGRADE_FROM:?the image the install is made with}"
to="${SFE_UPGRADE_TO:?the image it is upgraded to}"
port="${SFE_UPGRADE_PORT:-18091}"
name="${SFE_UPGRADE_NAME:-sfe-upgrade-check}"
keep=false && [ "${1:-}" = "--keep" ] && keep=true
here="$(cd "$(dirname "$0")" && pwd)"
repo="$(cd "$here/../../.." && pwd)"
work="$(mktemp -d)"
# curl is a Windows program in Git Bash, and MSYS_NO_PATHCONV (for docker's paths) stops the path's conversion.
jar="$(cygpath -m "$work" 2>/dev/null || echo "$work")/cookies.txt"
base="http://127.0.0.1:$port"
password='upgrade check password 1'
export MSYS_NO_PATHCONV=1
failures=0

check() { # check <label> <condition result: 0 = pass>
    if [ "$2" = 0 ]; then echo "PASS $1"; else echo "FAIL $1"; failures=$((failures + 1)); fi
}
api() { curl -s -b "$jar" -c "$jar" -H 'X-SFE-Request: 1' -H 'Content-Type: application/json' "$@"; }
status() { curl -s -o /dev/null -w '%{http_code}' -b "$jar" "$@"; }
cleanup() {
    docker rm -f "$name" >/dev/null 2>&1
    $keep || docker volume rm "$name-data" "$name-database" "$name-cache" >/dev/null 2>&1
    rm -rf "$work"
}
trap cleanup EXIT

# The library: pictures, a video, HEIC and RAW, from the committed samples.
library="$work/library"
mkdir -p "$library/Photos" "$library/Videos"
cp "$repo/tests/samples/media/mandelbrot-640x480.jpg" "$repo/tests/samples/media/testsrc-160x120.jpg" "$library/Photos/"
cp "$repo/tests/samples/formats/still.heic" "$repo/tests/samples/formats/grid-rotated.heic" \
    "$repo/tests/samples/formats/preview.dng" "$library/Photos/"
cp "$repo/tests/samples/media/testsrc-1s-320x180.mp4" "$library/Videos/"
library_mount="$(cd "$library" && (pwd -W 2>/dev/null || pwd))"

start() { # start <image>: the container on the same volumes, until /health/ready answers
    docker rm -f "$name" >/dev/null 2>&1
    docker run -d --name "$name" -p "127.0.0.1:$port:8080" \
        -e Sfe__Setup__Code=upgrade-check-code -e SFE_DATABASE_DIR=/database -e SFE_CACHE_DIR=/cache \
        -v "$name-data:/data" -v "$name-database:/database" -v "$name-cache:/cache" \
        -v "$library_mount:/library:ro" "$1" >/dev/null || return 1
    for _ in $(seq 90); do
        [ "$(status "$base/health/ready")" = 200 ] && return 0
        sleep 1
    done
    docker logs "$name" | tail -20
    return 1
}
thumbnails() { # the thumbnails' statuses, one line
    for file in Photos/mandelbrot-640x480.jpg Photos/still.heic Photos/grid-rotated.heic Photos/preview.dng \
        Videos/testsrc-1s-320x180.mp4; do
        printf '%s=%s ' "$file" "$(status "$base/api/v1/thumbnails/$file")"
    done
}
cache_files() { # the cached files with their time and size (not the work folder)
    docker exec "$name" sh -c 'cd /cache && find . -type f -not -path "./work/*" -printf "%T@ %s %p\n" | sort'
}
exposure_ids() { api "$base/api/v1/system/exposure" | grep -o '"id":"[^"]*"' | tr '\n' ' '; }

echo "== $from: a new install"
start "$from" || { echo "FAIL $from didn't start"; exit 1; }
echo "   $(docker exec "$name" /usr/bin/ffmpeg -hide_banner -version | head -1)"
api --data "{\"code\":\"upgrade-check-code\",\"userName\":\"owner\",\"password\":\"$password\"}" \
    "$base/api/v1/setup" >/dev/null
api --data '{"path":""}' "$base/api/v1/scan" >/dev/null
for _ in $(seq 120); do
    api "$base/api/v1/scan" | grep -q -E '"state":"(running|idle)"' || break
    sleep 1
done
before_search="$(api "$base/api/v1/search?q=testsrc" | grep -o '"name":"[^"]*"' | sort | tr '\n' ' ')"
before_thumbnails="$(thumbnails)"
echo "   search: $before_search"
echo "   thumbnails: $before_thumbnails"
echo "   exposure: $(exposure_ids)"
before_cache="$(cache_files)"
docker exec "$name" sh -c 'ls -ln /data /database /cache' > "$work/owners-before.txt"

echo "== $to: the same volumes"
start "$to" || { echo "FAIL $to didn't start on the install of $from"; exit 1; }
echo "   $(docker exec "$name" /usr/bin/ffmpeg -hide_banner -version | head -1)"
# An image of another version shows the update page first: confirmed with the setup code, as a person would.
if api "$base/api/v1/migration" | grep -q '"status":"required"'; then
    echo "   the update page: $(api "$base/api/v1/migration" | grep -o '"databaseVersion":"[^"]*"')"
    api --data '{"code":"upgrade-check-code"}' "$base/api/v1/migration" >/dev/null
    for _ in $(seq 300); do
        api "$base/api/v1/migration" | grep -q -E '"status":"(required|running)"' || break
        sleep 1
    done
    check "the update ends" "$(api "$base/api/v1/migration" | grep -q '"status":"none"'; echo $?)"
fi
check "the session of before is still valid" "$([ "$(status "$base/api/v1/browse?path=Photos")" = 200 ]; echo $?)"
api --data "{\"userName\":\"owner\",\"password\":\"$password\"}" "$base/api/v1/session/login" >/dev/null
check "the owner signs in" "$([ "$(status "$base/api/v1/browse?path=Photos")" = 200 ]; echo $?)"
after_search="$(api "$base/api/v1/search?q=testsrc" | grep -o '"name":"[^"]*"' | sort | tr '\n' ' ')"
check "the index answers the same search ($after_search)" \
    "$([ -n "$after_search" ] && [ "$after_search" = "$before_search" ]; echo $?)"
after_thumbnails="$(thumbnails)"
after_cache="$(cache_files)"
echo "   thumbnails: $after_thumbnails"
check "every thumbnail answers 200" "$([ "$(echo "$after_thumbnails" | grep -o '=200' | wc -l)" = 5 ]; echo $?)"
kept="$(comm -12 <(echo "$before_cache") <(echo "$after_cache") | wc -l)"
check "the thumbnails made before are kept, not made again ($kept of $(echo "$before_cache" | grep -c .))" \
    "$([ "$kept" -gt 0 ] && [ "$kept" = "$(echo "$before_cache" | grep -c .)" ]; echo $?)"
docker exec "$name" sh -c 'ls -ln /data /database /cache' > "$work/owners-after.txt"
check "the folders keep their owner" "$(diff -q <(awk '{print $3}' "$work/owners-before.txt" | sort -u) \
    <(awk '{print $3}' "$work/owners-after.txt" | sort -u) >/dev/null; echo $?)"
ids="$(exposure_ids)"
echo "   exposure: $ids"
check "the exposure check doesn't report an old ffmpeg" "$(echo "$ids" | grep -q old-ffmpeg; [ $? = 1 ]; echo $?)"
api "$base/api/v1/config" | grep -q '"thumbnails":true'
check "ffmpeg is found (features.thumbnails)" $?
for _ in $(seq 90); do
    health="$(docker inspect --format '{{.State.Health.Status}}' "$name")"
    [ "$health" = starting ] || break
    sleep 2
done
check "the container's health check says healthy ($health)" "$([ "$health" = healthy ]; echo $?)"
echo "== $failures failed"
[ "$failures" = 0 ]

#!/usr/bin/env bash
# rclone (in Docker) reads a running SFE through its network drive (agents/docs/features/webdav-server.md):
#   bash agents/tools/webdav-check/sfe.sh [--keep] [--davfs2] [--record <folder>]
# Builds SFE without its client into a scratch folder, starts it on http://localhost:5791 with a scratch library and
# database (WebDAV on), sets it up, makes an access token, then runs rclone lsjson, cat and copy against
# /dav/<slug>/ and compares what it got with the library; then a round trip of writes: rclone sync of a local folder
# into the drive, check, a second sync after changes (a file changed, one removed, one added), check, the library's
# bytes compared, and a sync back out, checked. Needs Docker running; light (a few small files).
# --davfs2: also mounts the drive with davfs2 (Alpine, privileged container; apk downloads davfs2), writes, edits,
# renames and deletes through it, and compares the library. --record <folder>: rclone's and davfs2's requests go
# through record.mjs, which writes rclone.json and davfs2.json there (the replayed sequences of DavRecordedTests).
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
repo="$(cd "$here/../../.." && pwd)"
port="${SFE_CHECK_PORT:-5791}"
image="rclone/rclone:1.68.2"
work="$(mktemp -d "${TEMP:-/tmp}/sfe-webdav-sfe-XXXXXX")"
lib="$work/library"
code="webdav-check-setup-code"
pid=""
recorder=""
KEEP=""
davfs2=""
record=""
while [ $# -gt 0 ]; do
    case "$1" in
        --keep) KEEP=--keep ;;
        --davfs2) davfs2=yes ;;
        --record) record="$2"; shift ;;
        *) echo "unknown option $1"; exit 2 ;;
    esac
    shift
done

cleanup() {
    [ -n "$pid" ] && kill "$pid" 2>/dev/null || true
    [ -n "$recorder" ] && kill "$recorder" 2>/dev/null || true
    [ "${1:-}" = "--keep" ] || rm -rf "$work"
}
trap 'cleanup "$KEEP"' EXIT

# The library: names with spaces, accents and a hidden file, and one file of 1 MB.
mkdir -p "$lib/Photos" "$lib/Empty folder"
printf 'hello from SFE\n' > "$lib/a b.txt"
printf 'sync state\n' > "$lib/.hidden"
head -c 1048576 /dev/urandom > "$lib/Photos/été 1.jpg"

echo "== building SFE (without its client) into $work/build"
dotnet build "$repo/src/Sfe.Api/Sfe.Api.csproj" -p:SfeSkipWebClient=true --artifacts-path "$work/build" -v q \
    -nologo >"$work/build.log" 2>&1 || { tail -20 "$work/build.log"; exit 1; }

echo "== starting SFE on http://localhost:$port"
win() { cygpath -w "$1" 2>/dev/null || echo "$1"; }
Urls="http://localhost:$port" Sfe__Root="$(win "$lib")" Sfe__Database__Provider=Sqlite \
    ConnectionStrings__Sfe="Data Source=$(win "$work/sfe.db")" Sfe__SettingsFile="$(win "$work/settings.json")" \
    Sfe__Thumbnails__CacheDirectory="$(win "$work/thumbs")" Sfe__Setup__Code="$code" \
    Sfe__Setup__CodeFile="$(win "$work/setup-code.txt")" Sfe__InstallationFile="$(win "$work/installation.json")" \
    Sfe__Security__KeysDirectory="$(win "$work/keys")" Sfe__Logs__Directory="$(win "$work/logs")" \
    Sfe__Mode=External Sfe__WebDav__Enabled=true Sfe__OpenBrowser=false \
    dotnet "$work/build/bin/Sfe.Api/debug/Sfe.Api.dll" --contentRoot "$(win "$repo/src/Sfe.Api")" --no-browser \
    --no-logo >"$work/sfe.log" 2>&1 &
pid=$!
base="http://localhost:$port"
for _ in $(seq 1 60); do
    curl -fs "$base/api/v1/session" >/dev/null 2>&1 && break
    sleep 1
done
curl -fs "$base/api/v1/session" >/dev/null || { tail -20 "$work/sfe.log"; exit 1; }

echo "== setting up an administrator and an access token"
jar="$work/cookies.txt"
json() { node -e "let s='';process.stdin.on('data',d=>s+=d).on('end',()=>console.log(eval('JSON.parse(s)'+process.argv[1])))" "$1"; }
curl -fs -c "$jar" -H 'X-SFE-Request: 1' -H 'Content-Type: application/json' \
    -d "{\"code\":\"$code\",\"userName\":\"admin\",\"password\":\"check-password-0123\"}" "$base/api/v1/setup" >/dev/null
slug="$(curl -fs -b "$jar" "$base/api/v1/session" | json '.tenant.slug')"
secret="$(curl -fs -b "$jar" -H 'X-SFE-Request: 1' -H 'Content-Type: application/json' -d '{"name":"rclone"}' \
    "$base/api/v1/me/tokens" | json '.secret')"
obscured="$(docker run --rm "$image" obscure "$secret")"
# With --record, clients reach SFE through record.mjs on the next port, which writes what they send.
dav_port="$port"
recording() {
    [ -z "$record" ] && return 0
    [ -n "$recorder" ] && kill "$recorder" 2>/dev/null && sleep 1
    mkdir -p "$record"
    dav_port=$((port + 1))
    node "$here/record.mjs" "$dav_port" "$base" "$(win "$record")/$1.json" >"$work/record-$1.log" 2>&1 &
    recorder=$!
    sleep 1
}
recording rclone
remote=(--webdav-url "http://host.docker.internal:$dav_port/dav/$slug/" --webdav-user admin --webdav-pass "$obscured")
rclone() { MSYS_NO_PATHCONV=1 docker run --rm --add-host=host.docker.internal:host-gateway -v "$(win "$work"):/work" \
    "$image" -q "$@" "${remote[@]}"; }

status=0
check() { if [ "$1" = "$2" ]; then echo "ok   $3"; else echo "FAIL $3: expected [$1], got [$2]"; status=1; fi; }

echo "== rclone against /dav/$slug/"
listed="$(rclone lsjson -R :webdav: | node -e "let s='';process.stdin.on('data',d=>s+=d).on('end',()=>
    console.log(JSON.parse(s).map(i=>i.Path+(i.IsDir?'/':':'+i.Size)).sort().join('|')))")"
check '.hidden:11|Empty folder/|Photos/|Photos/été 1.jpg:1048576|a b.txt:15' "$listed" "lsjson -R lists every item"
check 'hello from SFE' "$(rclone cat ':webdav:a b.txt')" "cat reads a file"
rclone copy :webdav: /work/copy >/dev/null
check "$(sha256sum < "$lib/Photos/été 1.jpg")" "$(sha256sum < "$work/copy/Photos/été 1.jpg")" "copy brings the same bytes"
echo "== rclone sync and check, both ways"
up="$work/up"
mkdir -p "$up/Trip/Day 1" "$up/Notes"
printf 'first
' > "$up/Notes/todo.txt"
printf 'gone soon
' > "$up/Notes/old.txt"
head -c 300000 /dev/urandom > "$up/Trip/Day 1/à la plage.jpg"
synced() { rclone sync /work/up :webdav:Synced >/dev/null 2>&1 && rclone check /work/up :webdav:Synced >/dev/null 2>&1     && echo yes || echo no; }
check yes "$(synced)" "sync then check: the drive holds the folder"
printf 'second, longer
' > "$up/Notes/todo.txt"
rm "$up/Notes/old.txt"
printf 'new
' > "$up/Notes/new.txt"
check yes "$(synced)" "sync after changes then check"
check "$(sha256sum < "$up/Notes/todo.txt")" "$(sha256sum < "$lib/Synced/Notes/todo.txt")" "the library has the new content"
check no "$([ -e "$lib/Synced/Notes/old.txt" ] && echo yes || echo no)" "a file removed by sync is gone from the library"
rclone sync :webdav:Synced /work/down >/dev/null 2>&1
check yes "$(rclone check /work/down :webdav:Synced >/dev/null 2>&1 && echo yes || echo no)" "sync back out then check"

[ -n "$davfs2" ] && { recording davfs2; . "$here/davfs2.sh"; }

refused="$(MSYS_NO_PATHCONV=1 docker run --rm --add-host=host.docker.internal:host-gateway "$image" lsjson :webdav: \
    --webdav-url "http://host.docker.internal:$port/dav/$slug/" --webdav-user admin \
    --webdav-pass "$(docker run --rm "$image" obscure check-password-0123)" 2>&1 || true)"
case "$refused" in *401*) echo "ok   the account's password is refused";;
    *) echo "FAIL the account's password: $refused"; status=1;; esac
exit $status

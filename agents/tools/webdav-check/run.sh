#!/usr/bin/env bash
# Runs WebDavLiveTests against two real WebDAV servers in Docker (Apache mod_dav, rclone), then removes them.
#   bash agents/tools/webdav-check/run.sh [--keep]
# Needs Docker running and openssl (Git Bash has it). Light: two containers of under 100 MB of memory each, files in
# 64 MB tmpfs mounts, test files of a few kB to 3 MB. --keep leaves the servers up (docker compose … down later).
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
repo="$(cd "$here/../../.." && pwd)"
certs="${TMPDIR:-${TEMP:-/tmp}}/sfe-webdav-certs"
mkdir -p "$certs"
if [ ! -f "$certs/cert.pem" ]; then
    MSYS_NO_PATHCONV=1 openssl req -x509 -newkey rsa:2048 -nodes -days 3650 -subj "/CN=localhost" \
        -addext "subjectAltName=DNS:localhost,IP:127.0.0.1" \
        -keyout "$certs/key.pem" -out "$certs/cert.pem" 2>/dev/null
    chmod 644 "$certs/key.pem"
fi
export SFE_WEBDAV_CERTS="$certs"
export COMPOSE_BAKE=false  # bake asks for file-system grants on Windows
compose=(docker compose -f "$here/docker-compose.yml")
"${compose[@]}" up -d --build --wait 2>&1 | tail -3
cleanup() { [ "${1:-}" = "--keep" ] || "${compose[@]}" down -v --remove-orphans >/dev/null 2>&1; }
trap 'cleanup "${KEEP:-}"' EXIT
[ "${1:-}" = "--keep" ] && KEEP=--keep

status=0
for server in "apache https://localhost:8441/dav/" "rclone https://localhost:8442/"; do
    set -- $server
    echo "== $1 ($2)"
    SFE_TEST_WEBDAV_ADDRESS="$2" SFE_TEST_WEBDAV_CERT="$certs/cert.pem" \
        node "$repo/agents/tools/tests/run.mjs" dotnet -- -p:SfeSkipWebClient=true \
        --filter "FullyQualifiedName~WebDavLiveTests" || status=1
done
exit $status

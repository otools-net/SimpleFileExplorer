#!/usr/bin/env bash
# Runs WebDavLiveTests and NextcloudLiveTests against a real Nextcloud in Docker (SQLite), then removes it.
#   bash agents/tools/nextcloud-check/run.sh [--keep]
# Needs Docker running and openssl (Git Bash has it). The image is large (about 1.3 GB, pulled once); the server runs
# with 512 MB of memory at most, test files of a few bytes to 3 MB. --keep leaves it up (docker compose … down -v).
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

# Signs in with an app password, as people do; a second account shares a folder for viewing only.
occ() { "${compose[@]}" exec -T -u www-data nextcloud php occ "$@"; }
app_password="$(occ user:auth-tokens:add ann </dev/null 2>/dev/null | tail -1 | tr -d '\r')"
occ user:list | grep -q "bob:" \
    || OC_PASS="pass word:2" "${compose[@]}" exec -T -u www-data -e OC_PASS nextcloud \
        php occ user:add --password-from-env bob >/dev/null

SFE_TEST_WEBDAV_ADDRESS="https://localhost:8443/" SFE_TEST_WEBDAV_KIND=nextcloud \
    SFE_TEST_WEBDAV_PASSWORD="$app_password" SFE_TEST_WEBDAV_CERT="$certs/cert.pem" \
    SFE_TEST_NEXTCLOUD_SHARER=bob SFE_TEST_NEXTCLOUD_SHARER_PASSWORD="pass word:2" \
    node "$repo/agents/tools/tests/run.mjs" dotnet -- -p:SfeSkipWebClient=true \
    --filter "FullyQualifiedName~WebDavLiveTests|FullyQualifiedName~NextcloudLiveTests"

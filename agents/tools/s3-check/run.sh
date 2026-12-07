#!/usr/bin/env bash
# Runs S3LiveTests against two real S3-compatible servers in Docker (Garage, RustFS, behind nginx for https), then
# removes them.
#   bash agents/tools/s3-check/run.sh [--keep]
# Needs Docker running and openssl (Git Bash has it). Light: three containers of under 256 MB of memory each, data in
# 96 MB tmpfs mounts, test files of a few bytes to 11 MB. --keep leaves the servers up (docker compose … down later).
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
repo="$(cd "$here/../../.." && pwd)"
certs="${TMPDIR:-${TEMP:-/tmp}}/sfe-s3-certs"
mkdir -p "$certs"
if [ ! -f "$certs/cert.pem" ]; then
    MSYS_NO_PATHCONV=1 openssl req -x509 -newkey rsa:2048 -nodes -days 3650 -subj "/CN=localhost" \
        -addext "subjectAltName=DNS:localhost,IP:127.0.0.1" \
        -keyout "$certs/key.pem" -out "$certs/cert.pem" 2>/dev/null
    chmod 644 "$certs/key.pem"
fi
native() { command -v cygpath >/dev/null && cygpath -m "$1" || echo "$1"; }
export SFE_S3_CERTS="$(native "$certs")"
export COMPOSE_BAKE=false  # bake asks for file-system grants on Windows
# A Windows path: MSYS_NO_PATHCONV (needed for /garage) would leave a /c/… path unreadable to Docker.
compose=(docker compose -f "$(native "$here/docker-compose.yml")")
"${compose[@]}" up -d --wait 2>&1 | tail -3
cleanup() { [ "${1:-}" = "--keep" ] || "${compose[@]}" down -v --remove-orphans >/dev/null 2>&1; }
trap 'cleanup "${KEEP:-}"' EXIT
[ "${1:-}" = "--keep" ] && KEEP=--keep

# Garage starts without a layout, bucket or key: one node, a bucket, a key of known id and secret allowed on it.
garage_key=GK0123456789abcdef01234567
garage_secret=0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef
garage() { MSYS_NO_PATHCONV=1 "${compose[@]}" exec -T garage /garage "$@" 2>&1 | grep -v "INFO" || true; }
if ! garage bucket info sfe-check | grep -q "$garage_key"; then
    node="$(garage node id -q | cut -c1-16)"
    garage layout assign -z dc1 -c 64M "$node" >/dev/null
    garage layout apply --version 1 >/dev/null
    garage bucket create sfe-check >/dev/null
    garage key import --yes "$garage_key" "$garage_secret" -n sfe-check >/dev/null
    garage bucket allow --read --write --owner sfe-check --key sfe-check >/dev/null
fi

export SFE_TEST_S3_CERT="$(native "$certs/cert.pem")" SFE_TEST_S3_BUCKET=sfe-check
status=0
run() {
    echo "== $1 ($2)"
    SFE_TEST_S3_ADDRESS="$2" SFE_TEST_S3_REGION="$3" SFE_TEST_S3_ACCESS_KEY="$4" SFE_TEST_S3_SECRET_KEY="$5" \
        SFE_TEST_S3_CREATE_BUCKET="$6" \
        node "$repo/agents/tools/tests/run.mjs" dotnet -- -p:SfeSkipWebClient=true \
        --filter "FullyQualifiedName~S3LiveTests" || status=1
}
run garage https://localhost:8451 garage "$garage_key" "$garage_secret" 0
run rustfs https://localhost:8452 us-east-1 sfe-check "sfe-check-secret/1" 1
exit $status

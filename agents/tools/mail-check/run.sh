#!/usr/bin/env bash
# Runs MailLiveTests against three Mailpit servers in Docker (STARTTLS, TLS, plain), then removes them.
#   bash agents/tools/mail-check/run.sh [--keep]
# Needs Docker running and openssl (Git Bash has it). Light: three containers of 128 MB at most, messages of a few
# hundred bytes kept in memory. --keep leaves the servers up (docker compose -f … down later). Never run in CI.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
repo="$(cd "$here/../../.." && pwd)"
keys="${TMPDIR:-${TEMP:-/tmp}}/sfe-mail-keys"
mkdir -p "$keys"
if [ ! -f "$keys/server.crt" ]; then
    # A certificate the servers made themselves, for the name localhost: no authority vouches for it.
    MSYS_NO_PATHCONV=1 openssl req -x509 -newkey rsa:2048 -nodes -days 365 -subj "/CN=localhost" \
        -addext "subjectAltName=DNS:localhost,IP:127.0.0.1" \
        -keyout "$keys/server.key" -out "$keys/server.crt" 2>/dev/null
    chmod 644 "$keys/server.key" "$keys/server.crt"
fi
export SFE_MAIL_KEYS="$keys"
compose=(docker compose -f "$here/docker-compose.yml")
"${compose[@]}" up -d --wait 2>&1 | tail -3
cleanup() { [ "${1:-}" = "--keep" ] || "${compose[@]}" down --remove-orphans >/dev/null 2>&1; }
trap 'cleanup "${KEEP:-}"' EXIT
[ "${1:-}" = "--keep" ] && KEEP=--keep
sleep 2 # the servers listen a moment after their containers start

SFE_TEST_MAIL_CERT="$(cygpath -w "$keys/server.crt" 2>/dev/null || echo "$keys/server.crt")" \
    node "$repo/agents/tools/tests/run.mjs" dotnet -- -p:SfeSkipWebClient=true \
    --filter "FullyQualifiedName~Tests.MailLiveTests"

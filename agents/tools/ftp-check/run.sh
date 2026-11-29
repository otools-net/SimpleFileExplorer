#!/usr/bin/env bash
# Runs FtpLiveTests against two real FTP servers in Docker (SFTPGo on three ports, vsftpd), then removes them.
#   bash agents/tools/ftp-check/run.sh [--keep]
# Needs Docker running and openssl (Git Bash has it). Light: two containers of 64-128 MB of memory, test files of a
# few kB to 3 MB. --keep leaves the servers up (docker compose -f … down -v later). Never run in CI.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
repo="$(cd "$here/../../.." && pwd)"
keys="${TMPDIR:-${TEMP:-/tmp}}/sfe-ftp-keys"
mkdir -p "$keys"
if [ ! -f "$keys/server.crt" ]; then
    # A certificate the server made itself, for the name localhost: this computer doesn't trust it.
    MSYS_NO_PATHCONV=1 openssl req -x509 -newkey rsa:2048 -nodes -days 365 -subj "/CN=localhost" \
        -addext "subjectAltName=DNS:localhost,IP:127.0.0.1" \
        -keyout "$keys/server.key" -out "$keys/server.crt" 2>/dev/null
    chmod 644 "$keys/server.key" "$keys/server.crt"
fi
# SFTPGo's account, loaded at each start of its container.
cat > "$keys/users.json" <<JSON
{"users": [{"id": 1, "status": 1, "username": "ann", "password": "pass word 1",
  "home_dir": "/srv/sftpgo/data/ann", "permissions": {"/": ["*"]}}],
 "folders": [], "admins": [], "version": 16}
JSON
chmod 644 "$keys/users.json"
export SFE_FTP_KEYS="$keys"
compose=(docker compose -f "$here/docker-compose.yml")
"${compose[@]}" up -d --wait 2>&1 | tail -3
cleanup() { [ "${1:-}" = "--keep" ] || "${compose[@]}" down -v --remove-orphans >/dev/null 2>&1; }
trap 'cleanup "${KEEP:-}"' EXIT
[ "${1:-}" = "--keep" ] && KEEP=--keep
sleep 2 # the servers listen a moment after their containers start

status=0
# name, address, password, plain, container restarted by a test
for server in "sftpgo-explicit|localhost:2121|pass word 1||sfe-ftp-check-sftpgo-1" \
    "sftpgo-implicit|ftps://localhost:2990|pass word 1||" \
    "sftpgo-plain|localhost:2123|pass word 1|1|" \
    "vsftpd|localhost:2122|pass-word-1||sfe-ftp-check-vsftpd-1"; do
    IFS='|' read -r name address password plain container <<<"$server"
    echo "== $name ($address)"
    SFE_TEST_FTP_ADDRESS="$address" SFE_TEST_FTP_PASSWORD="$password" SFE_TEST_FTP_PLAIN="$plain" \
        SFE_TEST_FTP_CONTAINER="$container" \
        node "$repo/agents/tools/tests/run.mjs" dotnet -- -p:SfeSkipWebClient=true \
        --filter "FullyQualifiedName~Tests.FtpLiveTests" || status=1
done
exit $status

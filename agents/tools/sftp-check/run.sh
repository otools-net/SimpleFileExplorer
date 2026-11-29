#!/usr/bin/env bash
# Runs SftpLiveTests against two real SFTP servers in Docker (OpenSSH, SFTPGo), then removes them.
#   bash agents/tools/sftp-check/run.sh [--keep]
# Needs Docker running and ssh-keygen (Git Bash has it). Light: two containers of about 100 MB of memory each, test
# files of a few kB to 3 MB. --keep leaves the servers up (docker compose -f … down later). Never run in CI.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
repo="$(cd "$here/../../.." && pwd)"
keys="${TMPDIR:-${TEMP:-/tmp}}/sfe-sftp-keys"
mkdir -p "$keys"
if [ ! -f "$keys/id" ]; then
    ssh-keygen -q -t ed25519 -N "phrase 1" -C "sfe-sftp-check" -f "$keys/id"
    chmod 644 "$keys/id.pub"
fi
# SFTPGo's account with the password and the key, loaded at each start of its container.
cat > "$keys/users.json" <<JSON
{"users": [{"id": 1, "status": 1, "username": "ann", "password": "pass word 1",
  "public_keys": ["$(cat "$keys/id.pub")"], "home_dir": "/srv/sftpgo/data/ann", "permissions": {"/": ["*"]}}],
 "folders": [], "admins": [], "version": 16}
JSON
chmod 644 "$keys/users.json"
export SFE_SFTP_KEYS="$keys"
compose=(docker compose -f "$here/docker-compose.yml")
"${compose[@]}" up -d --wait 2>&1 | tail -3
cleanup() { [ "${1:-}" = "--keep" ] || "${compose[@]}" down -v --remove-orphans >/dev/null 2>&1; }
trap 'cleanup "${KEEP:-}"' EXIT
[ "${1:-}" = "--keep" ] && KEEP=--keep
sleep 2 # the servers listen a moment after their containers start

status=0
for server in "openssh localhost:2231/files" "sftpgo localhost:2232"; do
    set -- $server
    echo "== $1 ($2)"
    SFE_TEST_SFTP_ADDRESS="$2" SFE_TEST_SFTP_CONTAINER="sfe-sftp-check-$1-1" \
        SFE_TEST_SFTP_KEY="$keys/id" SFE_TEST_SFTP_PASSPHRASE="phrase 1" \
        node "$repo/agents/tools/tests/run.mjs" dotnet -- -p:SfeSkipWebClient=true \
        --filter "FullyQualifiedName~SftpLiveTests" || status=1
done
exit $status

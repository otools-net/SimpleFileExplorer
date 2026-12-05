#!/usr/bin/env bash
# Runs the .NET server tests on PostgreSQL: a server in Docker, SFE_TEST_POSTGRES pointing at it, then
# agents/tools/tests/run.mjs dotnet with the arguments given (after --), the server removed after.
# Usage: bash agents/tools/postgres-check/tests.sh [--version 18] [--keep] [-- <run.mjs dotnet arguments>]
# e.g.   bash agents/tools/postgres-check/tests.sh -- -p:SfeSkipWebClient=true --filter "FullyQualifiedName~Postgres"
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
repo="$(cd "$here/../../.." && pwd)"
version=18 keep=false args=()
while [ $# -gt 0 ]; do
  case "$1" in
    --version) version="$2"; shift 2 ;;
    --keep) keep=true; shift ;;
    --) shift; args=("$@"); break ;;
    *) echo "unknown argument: $1" >&2; exit 2 ;;
  esac
done

# Each run has its own container, so that runs of several sessions at once don't remove each other's server.
name="${SFE_POSTGRES_CONTAINER:-sfe-postgres-tests-$version-$$-$RANDOM}"
if docker container inspect "$name" >/dev/null 2>&1; then
  # Never another run's server: it may be in use.
  echo "A container named $name already exists: remove it (docker rm -f $name) or name another." >&2
  exit 1
fi
started=false
# Only this run's container, once started, and also when the run fails or is interrupted.
cleanup() { if $started && ! $keep; then docker rm -f "$name" >/dev/null 2>&1 || true; fi; }
trap cleanup EXIT
trap 'exit 130' INT
trap 'exit 143' TERM
# Set before `docker run`: an interruption while it starts the container still removes it (the name was free).
started=true
# Every test server keeps its own pool: room for many connections. fsync off: a scratch server, faster.
docker run -d --name "$name" -e POSTGRES_PASSWORD=sfe-tests -p 127.0.0.1:0:5432 -m 2g \
  "postgres:$version-alpine" -c max_connections=600 -c fsync=off -c synchronous_commit=off \
  -c full_page_writes=off >/dev/null
until docker exec "$name" pg_isready -U postgres -q 2>/dev/null; do sleep 1; done
sleep 2 # the image restarts the server once after its first set-up
until docker exec "$name" pg_isready -U postgres -q 2>/dev/null; do sleep 1; done
port="$(docker port "$name" 5432/tcp | head -1 | sed 's/.*://')"
echo "PostgreSQL $version on port $port (container $name$($keep && echo ', kept after the run'))"
export SFE_TEST_POSTGRES="Host=127.0.0.1;Port=$port;Username=postgres;Password=sfe-tests"
cd "$repo"
node agents/tools/tests/run.mjs dotnet -- "${args[@]}"

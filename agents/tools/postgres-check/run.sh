#!/usr/bin/env bash
# Runs probe.sql (and, with --dotnet, probe.cs) on PostgreSQL servers in Docker, one per version given.
# Usage: bash agents/tools/postgres-check/run.sh [--dotnet] [--no-sql] [--keep] [versions…]   (default versions: 15 17 18)
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
dotnet=false keep=false sql=true versions=()
for arg in "$@"; do
  case "$arg" in
    --dotnet) dotnet=true ;;
    --keep) keep=true ;;
    --no-sql) sql=false ;;
    *) versions+=("$arg") ;;
  esac
done
[ ${#versions[@]} -eq 0 ] && versions=(15 17 18)

# Each run has its own containers, so that runs of several sessions at once don't remove each other's server.
# SFE_POSTGRES_CONTAINER names it (with several versions, the version is added: <name>-<version>).
run_id="$$-$RANDOM"
container_name() {
  if [ -n "${SFE_POSTGRES_CONTAINER:-}" ]; then
    if [ ${#versions[@]} -eq 1 ]; then echo "$SFE_POSTGRES_CONTAINER"; else echo "$SFE_POSTGRES_CONTAINER-$1"; fi
  else
    echo "sfe-postgres-check-$1-$run_id"
  fi
}
for v in "${versions[@]}"; do
  name="$(container_name "$v")"
  if docker container inspect "$name" >/dev/null 2>&1; then
    # Never another run's server: it may be in use.
    echo "A container named $name already exists: remove it (docker rm -f $name) or name another." >&2
    exit 1
  fi
done

current=""
# Only this run's container, once started, and also when the run fails or is interrupted.
cleanup() { if [ -n "$current" ] && ! $keep; then docker rm -f "$current" >/dev/null 2>&1 || true; fi; }
trap cleanup EXIT
trap 'exit 130' INT
trap 'exit 143' TERM

for v in "${versions[@]}"; do
  name="$(container_name "$v")"
  # Set before `docker run`: an interruption while it starts the container still removes it (the name was free).
  current="$name"
  # Port 0: Docker picks a free one (fixed ports may be reserved on Windows).
  docker run -d --name "$name" -e POSTGRES_PASSWORD=sfe-check -p 127.0.0.1:0:5432 -m 1g "postgres:$v-alpine" >/dev/null
  until docker exec "$name" pg_isready -U postgres -q 2>/dev/null; do sleep 1; done
  sleep 2 # the image restarts the server once after its first set-up
  until docker exec "$name" pg_isready -U postgres -q 2>/dev/null; do sleep 1; done
  echo "######## PostgreSQL $v (container $name$($keep && echo ', kept after the run'))"
  $sql && docker exec -i "$name" psql -U postgres -X -q < "$here/probe.sql" 2>&1
  if $dotnet; then
    port="$(docker port "$name" 5432/tcp | head -1 | sed 's/.*://')"
    SFE_CHECK_POSTGRES="Host=127.0.0.1;Port=$port;Username=postgres;Password=sfe-check" \
      dotnet run --file "$here/probe.cs" 2>&1
  fi
  $keep || docker rm -f "$name" >/dev/null
  current=""
done

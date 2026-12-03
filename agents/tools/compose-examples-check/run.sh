#!/usr/bin/env bash
# Checks the compose examples of docker/ and the repository's docker-compose.yml (see README.md).
#   bash agents/tools/compose-examples-check/run.sh            # every file is a valid compose file
#   bash agents/tools/compose-examples-check/run.sh --live     # also starts the postgres, caddy and traefik examples
# --live needs Docker running. It uses the image sfe:proxy-check (built from this checkout when missing, or with
# --build), or the image named by SFE_IMAGE.
set -euo pipefail
here="$(cd "$(dirname "$0")" && { pwd -W 2>/dev/null || pwd; })"
repo="$(cd "$here/../../.." && { pwd -W 2>/dev/null || pwd; })"
live=false build=false
for arg in "$@"; do
    case "$arg" in --live) live=true ;; --build) build=true ;; *) echo "unknown option $arg" >&2; exit 2 ;; esac
done
export COMPOSE_BAKE=false MSYS_NO_PATHCONV=1 SFE_CHECK_DIR="$here"
failed=0
fail() { echo "FAIL: $*"; failed=1; }

for file in "$repo/docker-compose.yml" "$repo"/docker/*/docker-compose.yml; do
    if docker compose -f "$file" config -q; then echo "valid: ${file#"$repo"/}"; else fail "${file#"$repo"/}"; fi
done
for folder in "$repo"/docker/*/; do
    grep -q "($(basename "$folder")/docker-compose.yml)" "$repo/docker/README.md" \
        || fail "docker/README.md doesn't list $folder"
done
$live || exit $failed

image="${SFE_IMAGE:-sfe:proxy-check}"
if $build || ! docker image inspect "$image" >/dev/null 2>&1; then
    echo "== building $image (several minutes the first time)"
    docker build -q -t "$image" "$repo" >/dev/null
fi
password='examples check password 1'

# One example started with the overrides: $1 its folder, then the names of the override files.
start() {
    local name=$1 file
    shift
    compose=(docker compose -p sfe-examples-check -f "$repo/docker/$name/docker-compose.yml")
    compose+=(-f "$here/live.override.yml")
    for file in "$@"; do compose+=(-f "$here/$file"); done
    "${compose[@]}" down -v --remove-orphans >/dev/null 2>&1 || true
    "${compose[@]}" up -d 2>&1 | tail -1
}
stop() { "${compose[@]}" down -v --remove-orphans >/dev/null 2>&1 || true; }
trap stop EXIT
visit() { "${compose[@]}" exec -T visitor curl -sk -H 'X-SFE-Request: 1' "$@"; }
# Waits for SFE at $1, then creates the administrator with the setup code.
set_up() {
    local base=$1 status=
    for _ in $(seq 60); do
        status=$(visit -o /dev/null -w '%{http_code}' "$base/api/v1/setup" || true)
        [ "$status" = 200 ] && break
        sleep 2
    done
    [ "$status" = 200 ] || { fail "$base/api/v1/setup answers $status"; return 1; }
    visit -o /dev/null -H 'Content-Type: application/json' \
        --data "{\"code\":\"examples-check-setup-code\",\"userName\":\"owner\",\"password\":\"$password\"}" \
        "$base/api/v1/setup"
}
sign_in() {
    visit -H 'Content-Type: application/json' --data "{\"userName\":\"$2\",\"password\":\"$3\"}" "${@:4}" \
        "$1/api/v1/session/login"
}

# Behind the proxy of an example: the cookie is secure (SFE saw https) and SFE sees the visitor's own address.
check_proxy() {
    local name=$1 base=https://files.example.com cookie address seen
    echo "== $name"
    start "$name" "$name.override.yml"
    set_up "$base" || return 0
    cookie=$(sign_in "$base" owner "$password" -D - -o /dev/null | tr -d '\r' | grep -i '^set-cookie:' \
        | grep -ci '; secure' || true)
    [ "$cookie" -gt 0 ] && echo "ok: the sign-in cookie is secure" || fail "$name: the sign-in cookie isn't secure"
    sign_in "$base" "probe-$name" wrong -o /dev/null
    address=$("${compose[@]}" exec -T visitor hostname -i | tr -d '\r ')
    seen=$("${compose[@]}" logs --no-log-prefix sfe 2>/dev/null | grep "Sign-in refused for probe-$name from" \
        | head -1 | sed 's/.* from \([^ ]*\): .*/\1/' || true)
    [ "$seen" = "$address" ] && echo "ok: SFE sees the visitor's address ($seen)" \
        || fail "$name: SFE sees '$seen', the visitor is $address"
    stop
}

echo "== postgres"
start postgres
"${compose[@]}" exec -T visitor true 2>/dev/null || true
if set_up http://sfe:8080; then
    status=$(sign_in http://sfe:8080 owner "$password" -o /dev/null -w '%{http_code}')
    [ "$status" = 200 ] && echo "ok: set up and signed in" || fail "postgres: the sign-in answers $status"
    "${compose[@]}" exec -T db psql -U sfe -d sfe -tAc 'select count(*) from sfe."Users"' 2>/dev/null \
        | grep -q '^[1-9]' && echo "ok: the account is in PostgreSQL" || fail "postgres: no account in the database"
fi
stop
check_proxy caddy
check_proxy traefik
exit $failed

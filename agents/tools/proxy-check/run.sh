#!/usr/bin/env bash
# What SFE sees behind each usual reverse proxy, from two visitors of the "internet" (see README.md).
#   bash agents/tools/proxy-check/run.sh [--build] [--keep]
# Needs Docker running and openssl (Git Bash has it). --build rebuilds the SFE image from this checkout (else built
# only when missing); --keep leaves the containers up (docker compose -p sfe-proxy-check down -v later).
set -euo pipefail
# pwd -W: Windows paths for docker in Git Bash (MSYS_NO_PATHCONV, needed by the docker exec lines, stops their conversion).
here="$(cd "$(dirname "$0")" && { pwd -W 2>/dev/null || pwd; })"
repo="$(cd "$here/../../.." && { pwd -W 2>/dev/null || pwd; })"
build=false keep=false
for arg in "$@"; do
    case "$arg" in --build) build=true ;; --keep) keep=true ;; *) echo "unknown option $arg" >&2; exit 2 ;; esac
done

certs="${TMPDIR:-${TEMP:-/tmp}}/sfe-proxy-certs"
mkdir -p "$certs"
if [ ! -f "$certs/cert.pem" ]; then
    MSYS_NO_PATHCONV=1 openssl req -x509 -newkey rsa:2048 -nodes -days 3650 -subj "/CN=sfe.test" \
        -addext "subjectAltName=DNS:sfe.test" -keyout "$certs/key.pem" -out "$certs/cert.pem" 2>/dev/null
    chmod 644 "$certs/key.pem"
fi
export SFE_PROXY_CERTS="$certs" COMPOSE_BAKE=false MSYS_NO_PATHCONV=1

# SFE_CHECK_IMAGE: another tag, so that a worktree's build doesn't replace the image others use.
image="${SFE_CHECK_IMAGE:-sfe:proxy-check}"
export SFE_CHECK_IMAGE="$image"
if $build || ! docker image inspect "$image" >/dev/null 2>&1; then
    echo "== building $image (several minutes the first time)"
    docker build -q -t "$image" "$repo" >/dev/null
fi

compose=(docker compose -f "$here/docker-compose.yml")
"${compose[@]}" down -v --remove-orphans >/dev/null 2>&1 || true
"${compose[@]}" up -d 2>&1 | tail -1
$keep || trap '"${compose[@]}" down -v --remove-orphans >/dev/null 2>&1' EXIT

# "This computer": a request made inside the SFE container's network (busybox wget of the nginx container).
local_get() {
    "${compose[@]}" exec -T nginx wget -q -S -O /dev/null "$@" 2>&1 | awk '/HTTP\//{print $2; exit}'
}
password='proxy check password 1'
for _ in $(seq 60); do
    [ -n "$(local_get http://localhost:8080/api/v1/setup)" ] && break
    sleep 2
done
"${compose[@]}" exec -T nginx wget -q -O /dev/null --header 'X-SFE-Request: 1' \
    --header 'Content-Type: application/json' \
    --post-data "{\"code\":\"proxy-check-setup-code\",\"userName\":\"owner\",\"password\":\"$password\"}" \
    http://localhost:8080/api/v1/setup
echo "== on this computer (localhost:8080, no proxy): api/browse answers $(local_get \
    'http://localhost:8080/api/v1/browse?probe=local') (401 = Local's gate passed, 403 = refused)"

# One visitor's request to the proxy on port $port: visitor a or b, then curl's arguments.
visit() {
    local who=$1
    shift
    "${compose[@]}" exec -T "visitor-$who" curl -sk --resolve "sfe.test:$port:172.31.250.2" "$@"
}
sign_in() {
    visit "$1" -H 'X-SFE-Request: 1' -H 'Content-Type: application/json' \
        --data "{\"userName\":\"$2\",\"password\":\"$3\"}" "${@:4}" "https://sfe.test:$port/api/v1/session/login?probe=$name"
}

verdict() { case "$1" in 401) echo "passes (401)" ;; 403) echo "refuses (403)" ;; *) echo "$1" ;; esac; }

printf '\n| Proxy | Host SFE is given | Address seen | Local gate, curl | Local gate, a browser | Cookie Secure |'
printf ' One sign-in limit for two visitors |\n|---|---|---|---|---|---|---|\n'
for scenario in nginx-bare:8001 nginx-headers:8002 caddy:8003 traefik:8004 apache:8005 apache-preserve-host:8006 \
    apache-docs:8007; do
    name=${scenario%%:*} port=${scenario##*:}
    gate=$(visit a -o /dev/null -w '%{http_code}' "https://sfe.test:$port/api/v1/browse?probe=$name")
    # A browser's request from the app's page: its Referer names the public host (LocalVisitor reads it).
    browser=$(visit a -o /dev/null -w '%{http_code}' -H "Referer: https://sfe.test:$port/" \
        -H 'Sec-Fetch-Site: same-origin' "https://sfe.test:$port/api/v1/browse?probe=$name-browser")
    gate=$(verdict "$gate") browser=$(verdict "$browser")
    cookie=$(sign_in a owner "$password" -D - -o /dev/null | tr -d '\r' | grep -i '^set-cookie:' \
        | grep -ci '; secure' || true)
    [ "$cookie" -gt 0 ] && secure=yes || secure=no
    # Ten: nginx's "localhost" alternates ::1 and 127.0.0.1, two keys of the throttle (five each).
    for _ in $(seq 10); do sign_in a "probe-$name" wrong -o /dev/null; done
    shared=$(sign_in b "probe-$name" wrong | grep -c 'Too many' || true)
    [ "$shared" -gt 0 ] && shared="yes: b blocked by a's failures" || shared=no
    logs=$("${compose[@]}" logs --no-log-prefix sfe 2>/dev/null)
    host=$(grep -o "Request starting [^ ]* GET [^ ]*browse?probe=$name" <<<"$logs" | head -1 \
        | sed 's#.* GET \([a-z]*://[^/]*\)/.*#\1#' || true)
    address=$(grep "Sign-in refused for probe-$name from" <<<"$logs" | head -1 \
        | sed 's/.* from \([^ ]*\): .*/\1/' || true)
    printf '| %s | %s | %s | %s | %s | %s | %s |\n' "$name" "${host:-?}" "${address:-?}" "$gate" "$browser" "$secure" \
        "$shared"
done
echo
echo "Visitors: a = 172.31.250.10, b = 172.31.250.11. 'Host SFE is given' is before UseForwardedHeaders."

# The fail2ban filter of the docs, on the log file SFE wrote meanwhile (its worker writes every 2 s).
sleep 4
work="$(mktemp -d)" && work="$(cd "$work" && { pwd -W 2>/dev/null || pwd; })"
"${compose[@]}" exec -T sfe sh -c 'cat /data/data/logs/sfe-*.log' >"$work/sfe.log"
expected=$(grep -c 'Sign-in refused for .* wrong name or password' "$work/sfe.log" || true)
matched=$(docker run --rm -v "$work:/work:ro" -v "$here/fail2ban:/f2b:ro" --entrypoint fail2ban-regex \
    crazymax/fail2ban:1.1.0 /work/sfe.log /f2b/filter.d/sfe.conf | awk '/^Lines:/{print $6}')
echo "fail2ban: the filter matched ${matched:-?} lines of the log, $expected wrong passwords in it"
rm -rf "$work"

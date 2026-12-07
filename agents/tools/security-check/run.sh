#!/usr/bin/env bash
# The internet set-up attacked from outside (internet-exposure plan step 7.1; see README.md).
#   bash agents/tools/security-check/run.sh [--build] [--keep]
# Needs Docker running and openssl (Git Bash has it). --build rebuilds the SFE image from this checkout (else built
# only when missing); --keep leaves the containers up (docker compose -p sfe-security-check down -v later).
# Prints one line per check, PASS or FAIL; exits 1 when one failed.
set -uo pipefail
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
    docker build -q -t "$image" "$repo" >/dev/null || exit 1
fi

compose=(docker compose -f "$here/docker-compose.yml")
"${compose[@]}" down -v --remove-orphans >/dev/null 2>&1 || true
"${compose[@]}" up -d 2>&1 | tail -1
$keep || trap '"${compose[@]}" down -v --remove-orphans >/dev/null 2>&1' EXIT

# The attacker's request: curl's arguments; answers "status" (or what -w asks).
hit() { "${compose[@]}" exec -T attacker curl -sk --resolve "sfe.test:443:172.31.251.2" --resolve "sfe.test:80:172.31.251.2" "$@"; }
status() { hit -o /dev/null -w '%{http_code}' "$@"; }
failed=0
check() { # name, expected (a regex), actual
    if [[ "$3" =~ ^($2)$ ]]; then echo "PASS  $1 ($3)"; else echo "FAIL  $1: expected $2, got $3"; failed=1; fi
}

for _ in $(seq 60); do [ "$(status https://sfe.test/api/v1/setup)" = 200 ] && break; sleep 2; done
password='security check password 1'
hit -o /dev/null -H 'X-SFE-Request: 1' -H 'Content-Type: application/json' \
    --data "{\"code\":\"security-check-setup-code\",\"userName\":\"owner\",\"password\":\"$password\"}" \
    https://sfe.test/api/v1/setup

echo "== Anonymous"
for route in browse config access/users system/info logs 'files/raw/a.txt' 'search?q=a' me/sessions; do
    check "anonymous GET $route" 401 "$(status "https://sfe.test/api/v1/$route")"
done
check "the setup again" '400|409' "$(status -H 'X-SFE-Request: 1' -H 'Content-Type: application/json' \
    --data '{"code":"security-check-setup-code","userName":"intruder","password":"intruder password 1"}' \
    https://sfe.test/api/v1/setup)"
check "the installation page without code" '401|403' "$(status https://sfe.test/api/v1/installation)"
migration=$(hit https://sfe.test/api/v1/migration)
check "version told to strangers" '' "$(grep -o '"appVersion":"[^"]\+"' <<<"$migration")"
check "hosting told to strangers" '"hosting":"other"' "$(grep -o '"hosting":"[a-zA-Z]*"' <<<"$migration")"

echo "== Health and metrics"
check "readiness told to strangers" 'Healthy' "$(hit https://sfe.test/health/ready)"
check "liveness told to strangers" 'Healthy' "$(hit https://sfe.test/health/live)"
check "metrics through the proxy on SFE's computer" 404 "$(status https://sfe.test/metrics)"
check "metrics with a made-up token" 404 "$(status -H 'Authorization: Bearer made-up-token-of-some-length' \
    https://sfe.test/metrics)"
check "metrics on SFE's own computer" 200 "$("${compose[@]}" exec -T nginx wget -q -S -O /dev/null \
    http://localhost:8080/metrics 2>&1 | awk '/HTTP\//{print $2; exit}')"
# Docker's first checks may still be running: up to a minute.
for _ in $(seq 30); do
    health=$(docker inspect --format '{{.State.Health.Status}}' "$("${compose[@]}" ps -q sfe)")
    [ "$health" = starting ] || break
    sleep 2
done
check "the container's health check" healthy "$health"

echo "== Transport"
check "plain http is redirected" 301 "$(status http://sfe.test/)"
headers=$(hit -D - -o /dev/null https://sfe.test/)
for header in 'Strict-Transport-Security' 'Content-Security-Policy' 'X-Content-Type-Options: nosniff' \
    'X-Frame-Options: DENY' 'Referrer-Policy: same-origin' 'Cross-Origin-Opener-Policy: same-origin' \
    'Cross-Origin-Resource-Policy: same-origin' 'Permissions-Policy'; do
    check "page header $header" 1 "$(grep -ci "^$header" <<<"$headers")"
done
api=$(hit -D - -o /dev/null https://sfe.test/api/v1/nothing-here)
check "error answer has nosniff" 1 "$(grep -ci '^X-Content-Type-Options: nosniff' <<<"$api")"
check "a foreign Host is refused" 400 "$(status -H 'Host: evil.example' https://sfe.test/)"

# Before the sign-in flood, which makes this address wait for sign-ins.
source "$here/shares.sh"

echo "== Sign-in"
cookie=$(hit -D - -o /dev/null -H 'X-SFE-Request: 1' -H 'Content-Type: application/json' \
    --data "{\"userName\":\"owner\",\"password\":\"$password\"}" https://sfe.test/api/v1/session/login \
    | tr -d '\r' | grep -i '^set-cookie: sfe.session')
check "session cookie Secure" 1 "$(grep -ci '; secure' <<<"$cookie")"
check "session cookie HttpOnly" 1 "$(grep -ci '; httponly' <<<"$cookie")"
check "session cookie SameSite" 1 "$(grep -ci '; samesite=lax' <<<"$cookie")"
check "a POST without X-SFE-Request (cross-site)" '400|403' "$(status -H 'Content-Type: application/json' \
    -H 'Origin: https://evil.example' --data '{"userName":"owner","password":"x"}' \
    https://sfe.test/api/v1/session/login)"
preflight=$(hit -D - -o /dev/null -X OPTIONS -H 'Origin: https://evil.example' \
    -H 'Access-Control-Request-Method: POST' -H 'Access-Control-Request-Headers: x-sfe-request' \
    https://sfe.test/api/v1/session/login)
check "no CORS granted to another site" 0 "$(grep -ci '^Access-Control-Allow-Origin' <<<"$preflight")"

flood() { # address header (empty for none): whether the 12th wrong password for "owner" was refused as too many
    local last=""
    for _ in $(seq 12); do
        last=$(hit -w '
%{http_code}' -H 'X-SFE-Request: 1' -H 'Content-Type: application/json'             ${1:+-H "X-Forwarded-For: $1"} --data '{"userName":"owner","password":"wrong guess"}'             https://sfe.test/api/v1/session/login)
    done
    # The throttle's "Too many failed attempts" (400), or the sign-in rate limit's 429 (10 a minute per address).
    if grep -q 'Too many' <<<"$last" || [ "$(tail -1 <<<"$last")" = 429 ]; then echo 1; else echo 0; fi
}
check "a flood from one address waits" 1 "$(flood '')"
# After the minute's rate limit: seven wrong passwords for another name, each claiming another address. Believed,
# the header would spread them over seven addresses and none would wait; ignored, the fifth makes the sixth wait.
sleep 61
last=""
for i in $(seq 7); do
    last=$(hit -H 'X-SFE-Request: 1' -H 'Content-Type: application/json' -H "X-Forwarded-For: 198.51.100.$i"         --data '{"userName":"probe","password":"wrong guess"}' https://sfe.test/api/v1/session/login)
done
check "a spoofed X-Forwarded-For changes nothing" 1 "$(grep -c 'Too many' <<<"$last")"
check "the owner still signs in from elsewhere" 200 "$("${compose[@]}" exec -T nginx wget -q -S -O /dev/null \
    --header 'X-SFE-Request: 1' --header 'Content-Type: application/json' \
    --post-data "{\"userName\":\"owner\",\"password\":\"$password\"}" http://localhost:8080/api/v1/session/login 2>&1 \
    | awk '/HTTP\//{print $2; exit}')"

echo
if [ "$failed" = 0 ]; then echo "All checks passed."; else echo "Some checks FAILED."; fi
exit "$failed"

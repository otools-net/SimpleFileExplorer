# Public links attacked from outside (agents/docs/features/public-shares-security.md). Sourced by run.sh after the
# set-up, before the sign-in flood (which makes the attacker's address wait for sign-ins): uses its hit, status,
# check, compose and password. An account "sharer" makes the links; the attacker opens them with its own cookie jars.

api=https://sfe.test/api/v1
post() { hit -H 'X-SFE-Request: 1' -H 'Content-Type: application/json' "$@"; }
field() { grep -o "\"$1\":\"\\?[^\",}]*" | head -1 | sed 's/.*:"\?//'; } # first value of a JSON field (no jq)

"${compose[@]}" exec -T -u 0 sfe sh -c 'mkdir -p /library/Album/Inside && echo holiday > /library/Album/a.txt \
    && echo inside > /library/Album/Inside/b.txt && echo private > /library/secret.txt && chmod -R a+rX /library \
    && chmod a+w /library/Album'

# The owner makes an account in the Users group (it has files.share); that account makes the links.
post -c /tmp/owner.jar -o /dev/null --data "{\"userName\":\"owner\",\"password\":\"$password\"}" \
    "$api/session/login"
users=$(hit -b /tmp/owner.jar "$api/access/groups" | grep -o '"id":[0-9]*,"tenantId":[0-9]*,"name":"Users"' \
    | grep -o '^"id":[0-9]*' | grep -o '[0-9]*')
sharer=$(post -b /tmp/owner.jar --data "{\"userName\":\"sharer\",\"password\":\"$password\",\"groupIds\":[$users]}" \
    "$api/access/users" | field id)
post -c /tmp/sharer.jar -o /dev/null --data "{\"userName\":\"sharer\",\"password\":\"$password\"}" \
    "$api/session/login"
open_share=$(post -b /tmp/sharer.jar --data '{"path":"Album","showSubfolders":false,"allowDownload":false}' \
    "$api/me/shares")
open_id=$(field id <<<"$open_share")
open_token=$(field link <<<"$open_share" | sed 's/^share#//')
locked_share=$(post -b /tmp/sharer.jar --data '{"path":"Album","password":"blue river seven"}' "$api/me/shares")
locked_id=$(field id <<<"$locked_share")
locked_token=$(field link <<<"$locked_share" | sed 's/^share#//')
check "the sharer made two links" 1 "$([[ "$open_id" =~ ^[0-9]+$ && "$locked_id" =~ ^[0-9]+$ ]] && echo 1)"

echo "== Public links"
opened=$(post -c /tmp/guest.jar -D - -o /dev/null --data "{\"token\":\"$open_token\"}" "$api/shared/open" \
    | tr -d '\r')
pass=$(grep -i "^set-cookie: sfe.share.$open_id=" <<<"$opened")
pass_value=${pass#*=}
pass_value=${pass_value%%;*}
check "a guest opens the link" 200 "$(awk '/^HTTP\//{print $2}' <<<"$opened" | tail -1)"
check "pass cookie scoped to its share" 1 "$(grep -ci "; path=/api/v1/shared/$open_id;\|; path=/api/v1/shared/$open_id\$" \
    <<<"$pass")"
check "pass cookie Secure" 1 "$(grep -ci '; secure' <<<"$pass")"
check "pass cookie HttpOnly" 1 "$(grep -ci '; httponly' <<<"$pass")"
check "pass cookie SameSite=Strict" 1 "$(grep -ci '; samesite=strict' <<<"$pass")"

summary=$(hit -b /tmp/guest.jar -D - -o /dev/null "$api/shared/$open_id" | tr -d '\r')
check "a shared answer is not indexed" 1 "$(grep -ci '^X-Robots-Tag: noindex' <<<"$summary")"
check "a shared answer is not kept by proxies" 1 "$(grep -ci '^Cache-Control: private, *no-store' <<<"$summary")"
check "a shared answer is not loaded by other sites" 1 \
    "$(grep -ci '^Cross-Origin-Resource-Policy: same-origin' <<<"$summary")"
check "the share page is not indexed" 1 \
    "$(hit -D - -o /dev/null https://sfe.test/share | grep -ci '^X-Robots-Tag: noindex')"

check "a share's id without its pass" 404 "$(status "$api/shared/$open_id")"
check "another share's id with this pass" 404 "$(status -b /tmp/guest.jar "$api/shared/$locked_id")"
check "this pass named for another share" 404 \
    "$(status -H "Cookie: sfe.share.$locked_id=$pass_value" "$api/shared/$locked_id/items")"
for path in '..' '../secret.txt' '%2e%2e%2fsecret.txt' '..%5csecret.txt' 'Inside/../../secret.txt' \
    '/library/secret.txt' 'a.txt::$DATA' '.sfe' 'Inside'; do
    for route in items raw thumbnail zip; do
        check "$route?path=$path (out of the link, or a folder it doesn't show)" 404 \
            "$(status -b /tmp/guest.jar "$api/shared/$open_id/$route?path=$path")"
    done
done
check "a download the link doesn't allow" 403 \
    "$(status -b /tmp/guest.jar "$api/shared/$open_id/raw?path=a.txt&download=true")"

for i in 1 2 3 4 5; do
    post -o /dev/null --data "{\"token\":\"$locked_token\",\"password\":\"guess number $i\"}" "$api/shared/open"
done
check "the right password after five wrong ones waits" 429 \
    "$(status -H 'X-SFE-Request: 1' -H 'Content-Type: application/json' \
        --data "{\"token\":\"$locked_token\",\"password\":\"blue river seven\"}" "$api/shared/open")"

post -b /tmp/owner.jar -o /dev/null -X PUT --data "{\"userName\":\"sharer\",\"disabled\":true,\"groupIds\":[$users]}" \
    "$api/access/users/$sharer"
check "a link whose owner was disabled" 404 "$(status -b /tmp/guest.jar "$api/shared/$open_id")"
post -b /tmp/owner.jar -o /dev/null -X PUT --data "{\"userName\":\"sharer\",\"groupIds\":[$users]}" \
    "$api/access/users/$sharer"
check "the same link once its owner is enabled again" 200 "$(status -b /tmp/guest.jar "$api/shared/$open_id")"

# Links that receive files (agents/docs/features/file-drop.md): the owner (an administrator, who may upload) makes
# one on Album, 30 bytes in all and 20 at most per file; the attacker sends files through it.
echo "== Links that receive files"
drop_share=$(post -b /tmp/owner.jar --data '{"path":"Album","uploadOnly":true,"dropLimit":30,"dropFileLimit":20}' \
    "$api/me/shares")
drop_id=$(field id <<<"$drop_share")
drop_token=$(field link <<<"$drop_share" | sed 's/^share#//')
post -c /tmp/dropper.jar -o /dev/null --data "{\"token\":\"$drop_token\"}" "$api/shared/open"
dpost() { post -b /tmp/dropper.jar "$@"; }
chunk() { status -X PUT -H 'X-SFE-Request: 1' -H 'Content-Type: application/octet-stream' "$@"; } # cookie, bytes, url
check "a guest opens the link that receives files" 200 "$(status -b /tmp/dropper.jar "$api/shared/$drop_id")"
check "its summary names no file of the folder" 0 "$(hit -b /tmp/dropper.jar "$api/shared/$drop_id" | grep -c 'a\.txt')"
for route in items 'items?path=Inside' 'raw?path=a.txt' 'raw?path=a.txt&download=true' 'thumbnail?path=a.txt' zip \
    'zip?path=a.txt' 'epub/-/x'; do
    check "it lists and gives nothing: $route" 404 "$(status -b /tmp/dropper.jar "$api/shared/$drop_id/$route")"
done
for name in '../escape.txt' 'Inside/x.txt' '..\escape.txt' '/library/escape.txt' 'a.txt::$DATA' 'A~1.TXT' '.' '..'; do
    check "a name that leaves the folder or means another file: $name" 400 "$(dpost -o /dev/null -w '%{http_code}' \
        --data "{\"name\":\"$name\",\"size\":1}" "$api/shared/$drop_id/uploads")"
done
check "a file larger than the link takes" 413 "$(dpost -o /dev/null -w '%{http_code}' \
    --data '{"name":"big.txt","size":21}' "$api/shared/$drop_id/uploads")"
upload=$(dpost --data '{"name":"a.txt","size":5}' "$api/shared/$drop_id/uploads" | field id)
chunk() { status -X PUT -H 'X-SFE-Request: 1' -H 'Content-Type: application/octet-stream' "$@"; } # as browsers send
check "a chunk past the size given" 400 "$(chunk -b /tmp/dropper.jar --data-binary 'other!' \
    "$api/shared/$drop_id/uploads/$upload?offset=0")"
check "a chunk of the size given" 200 "$(chunk -b /tmp/dropper.jar --data-binary 'other' \
    "$api/shared/$drop_id/uploads/$upload?offset=0")"
check "a chunk of this upload through a reading link" 404 "$(chunk -b /tmp/guest.jar --data-binary 'other' \
    "$api/shared/$open_id/uploads/$upload?offset=0")"
# An empty POST with Content-Length 0, as browsers send it (nginx answers 400 to one without any length).
check "a file sent under a name taken is finished" 204 "$(dpost -o /dev/null -w '%{http_code}' --data '' \
    "$api/shared/$drop_id/uploads/$upload/finish")"
check "the file there is never replaced" holiday "$("${compose[@]}" exec -T sfe cat /library/Album/a.txt | tr -d '\r')"
check "both are kept" 2 "$("${compose[@]}" exec -T sfe find /library/Album -maxdepth 1 -name 'a*.txt' | grep -c .)"
# 25 bytes are left: of four files of 10 bytes started at once, two fit.
for i in 1 2 3 4; do
    dpost -o /dev/null -w '%{http_code}' --data "{\"name\":\"p$i.txt\",\"size\":10}" "$api/shared/$drop_id/uploads" \
        >"/tmp/drop-start-$i" &
done
wait
starts=$(cat /tmp/drop-start-* | tr '\n' ' ')
check "files started at once can't pass the total (201 twice)" 2 "$(grep -o 201 <<<"$starts" | wc -l | tr -d ' ')"
check "the others are refused as full (409 twice)" 2 "$(grep -o 409 <<<"$starts" | wc -l | tr -d ' ')"
check "an upload of the drop link through the owner's own routes" 404 "$(chunk -b /tmp/owner.jar --data-binary 'x' \
    "$api/files/uploads/$upload?offset=0")"

# Links to a collection (A3.3, agents/docs/features/collections.md): the sharer's collection holds a file of Album and
# one of Private; the owner (an administrator) has a private and a shared collection of its own. Files are named by
# their ids in the index: the attacker tries the ids of other collections' files and guesses more.
echo "== Links to a collection"
"${compose[@]}" exec -T -u 0 sfe sh -c 'mkdir -p /library/Private && echo hidden > /library/Private/hidden.txt \
    && chmod -R a+rX /library/Private'
# Disabling the sharer above ended its session: it signs in again.
post -c /tmp/sharer.jar -o /dev/null --data "{\"userName\":\"sharer\",\"password\":\"$password\"}" \
    "$api/session/login"
album=$(post -b /tmp/sharer.jar --data '{"name":"Trip","paths":["Album/a.txt","Private/hidden.txt"]}' \
    "$api/collections" | field id)
owner_private=$(post -b /tmp/owner.jar --data '{"name":"Mine","paths":["secret.txt"]}' "$api/collections" | field id)
owner_shared=$(post -b /tmp/owner.jar --data '{"name":"Ours","shared":true,"paths":["secret.txt"]}' \
    "$api/collections" | field id)
check "the sharer can't share the owner's private collection" 404 "$(status -H 'X-SFE-Request: 1' \
    -H 'Content-Type: application/json' -b /tmp/sharer.jar --data "{\"collection\":$owner_private}" "$api/me/shares")"
check "nor the owner's collection shared with the space" 400 "$(status -H 'X-SFE-Request: 1' \
    -H 'Content-Type: application/json' -b /tmp/sharer.jar --data "{\"collection\":$owner_shared}" "$api/me/shares")"
album_share=$(post -b /tmp/sharer.jar --data "{\"collection\":$album}" "$api/me/shares")
album_id=$(field id <<<"$album_share")
album_token=$(field link <<<"$album_share" | sed 's/^share#//')
owner_link=$(post -b /tmp/owner.jar --data "{\"collection\":$owner_private}" "$api/me/shares")
post -c /tmp/album.jar -o /dev/null --data "{\"token\":\"$album_token\"}" "$api/shared/open"
post -c /tmp/other.jar -o /dev/null --data "{\"token\":\"$(field link <<<"$owner_link" | sed 's/^share#//')\"}" \
    "$api/shared/open"
listed=$(hit -b /tmp/album.jar "$api/shared/$album_id/items")
check "a guest lists the collection" 1 "$(grep -c '"name":"a.txt"' <<<"$listed")"
check "no folder of the library is named" 0 "$(grep -c 'Album\|Private' <<<"$listed")"
hidden_id=$(grep -o '"name":"hidden.txt","path":"[0-9]*"' <<<"$listed" | grep -o '[0-9]*"$' | tr -d '"')
secret_id=$(hit -b /tmp/other.jar "$api/shared/$(field id <<<"$owner_link")/items" | grep -o '"path":"[0-9]*"' \
    | head -1 | grep -o '[0-9]*')
private_rule="{\"path\":\"Private\",\"groupId\":$users,\"level\":\"hidden\"}"
post -b /tmp/owner.jar -o /dev/null -X PUT --data "$private_rule" "$api/access/folder-rules"
check "a file that the sharer no longer sees leaves the list" 0 \
    "$(hit -b /tmp/album.jar "$api/shared/$album_id/items" | grep -c 'hidden.txt')"
for id in "$hidden_id" "$secret_id"; do
    for route in items raw thumbnail zip; do
        check "$route?path=$id (outside the sharer's rights, or another collection's file)" 404 \
            "$(status -b /tmp/album.jar "$api/shared/$album_id/$route?path=$id")"
    done
done
for path in 'Album/a.txt' 'a.txt' '..%2fsecret.txt' "$hidden_id/x" "-$hidden_id" '%20'"$hidden_id"; do
    check "raw?path=$path (a path, not an id of the collection)" 404 \
        "$(status -b /tmp/album.jar "$api/shared/$album_id/raw?path=$path")"
done
a_id=$(grep -o '"name":"a.txt","path":"[0-9]*"' <<<"$listed" | grep -o '[0-9]*"$' | tr -d '"')
answered=0
for id in $(seq 1 $((a_id + 30))); do
    [[ "$(status -b /tmp/album.jar "$api/shared/$album_id/raw?path=$id")" == 200 ]] && answered=$((answered + 1))
done
check "guessing ids one by one gives only the collection's file" 1 "$answered"
check "the zip of the collection holds what the sharer may download" 200 \
    "$(status -b /tmp/album.jar "$api/shared/$album_id/zip")"
check "the zip names no folder" 0 "$(hit -b /tmp/album.jar "$api/shared/$album_id/zip" | grep -ac 'Album/\|Private/')"
hit -b /tmp/sharer.jar -o /dev/null -X DELETE -H 'X-SFE-Request: 1' "$api/collections/$album"
check "a collection deleted ends its link" 404 "$(status -b /tmp/album.jar "$api/shared/$album_id/items")"

# Guessing links: after the minute of the opening limit (30 a minute per address), 21 made-up links, each another
# lookup; by the twentieth the address waits, so the real link is refused too.
sleep 61
guesses=""
for _ in $(seq 21); do
    # A well-formed token: 8 random bytes (11 characters, the last one's spare bits zero) and 24 (32 characters).
    # Random characters would mostly not decode, and all such count as one lookup.
    lookup=$(head -c 8 /dev/urandom | base64 | tr '+/' '-_' | cut -c1-11)
    guess=$lookup$(head -c 24 /dev/urandom | base64 | tr '+/' '-_')
    guesses+="$(status -H 'X-SFE-Request: 1' -H 'Content-Type: application/json' --data "{\"token\":\"$guess\"}" \
        "$api/shared/open") "
done
check "made-up links are unknown" 404 "$(tr ' ' '\n' <<<"$guesses" | grep -v "^$" | sort -u | grep -v 429 | head -1)"
check "after twenty made-up links the address waits" 429 "$(status -H 'X-SFE-Request: 1' \
    -H 'Content-Type: application/json' --data "{\"token\":\"$open_token\"}" "$api/shared/open")"

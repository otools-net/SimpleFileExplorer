# davfs2 against a running SFE: sourced by sfe.sh --davfs2 (its variables and check()). Mounts /dav/<slug>/ in a
# privileged Alpine container (davfs2 1.7 from apk: needs the network the first time), then through the mount: lists,
# writes a new file, edits it (davfs2 locks it, sends PUT with If, unlocks), renames it, makes a folder, deletes a
# file, and unmounts (which sends what davfs2 still holds). The library is compared afterwards.
echo "== davfs2 against /dav/$slug/"
davfs_log="$work/davfs2.log"
cat >"$work/davfs2-run.sh" <<EOF
set -e
apk add --no-cache davfs2 >/dev/null
mkdir -p /mnt/sfe /etc/davfs2
url="http://host.docker.internal:$dav_port/dav/$slug/"
printf '%s admin %s\n' "\$url" "$secret" > /etc/davfs2/secrets
chmod 600 /etc/davfs2/secrets
printf 'use_locks 1\nask_auth 0\ndelay_upload 0\n' > /etc/davfs2/davfs2.conf
mount -t davfs "\$url" /mnt/sfe
ls -a /mnt/sfe > /work/davfs2-listing.txt
printf 'written by davfs2\n' > /mnt/sfe/davfs2.txt
sync; sleep 2
printf 'edited by davfs2\n' > /mnt/sfe/davfs2.txt
sync; sleep 2
mv /mnt/sfe/davfs2.txt /mnt/sfe/davfs2-renamed.txt
mkdir /mnt/sfe/davfs2-folder
rm "/mnt/sfe/a b.txt"
sync; sleep 2
umount /mnt/sfe
EOF
MSYS_NO_PATHCONV=1 docker run --rm --privileged --add-host=host.docker.internal:host-gateway \
    -v "$(win "$work"):/work" alpine:latest sh /work/davfs2-run.sh >"$davfs_log" 2>&1 \
    || { echo "FAIL davfs2 run:"; tail -20 "$davfs_log"; status=1; }
check yes "$(grep -qx 'Photos' "$work/davfs2-listing.txt" 2>/dev/null && echo yes || echo no)" "davfs2 lists the space"
check "edited by davfs2" "$(cat "$lib/davfs2-renamed.txt" 2>/dev/null)" "davfs2 wrote, edited and renamed a file"
check yes "$([ -d "$lib/davfs2-folder" ] && echo yes || echo no)" "davfs2 made a folder"
check no "$([ -e "$lib/a b.txt" ] && echo yes || echo no)" "davfs2 deleted a file"
check no "$([ -e "$lib/davfs2.txt" ] && echo yes || echo no)" "the old name is gone"

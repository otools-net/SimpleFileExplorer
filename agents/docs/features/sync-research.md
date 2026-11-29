# Sync: research before building (step 7.1)

About: IDEA-021 (saved sync jobs between any two SFE places), the owner's choice to **build on SFE transfers**
(`src/Sfe.Core/Transfers/`, [transfers](transfers.md)), and what step 7.2 of the
[release 2.0 plan](../development/release-2.0-plan.md) should take from existing tools. Written 2026-11-29 from the
tools' documentation; nothing was installed or measured.

## Verdict

**The choice holds: build on SFE transfers.** None of the tools below can run inside SFE's rules (rights, folder
rules, protected places, the trash, tags, the index, the connections' sign-ins and gates) without SFE doing most of
the work again around it, and each would add a second process, a second credential store and a second error model.
What they do well is mostly *rules about when not to delete*, which are cheap to copy (see "Taken for 7.2").

## The tools

| Tool | What it is | Two-way | Remotes | Fits SFE? |
|---|---|---|---|---|
| rclone `sync` / `copy` | one-way, one run, Go binary (MIT) | no | ~70, all of SFE's kinds | possible as a child process; see below |
| rclone `bisync` | two-way from saved listings; beta until v1.71 (2025), stable since | yes | as rclone | two-way not asked for 2.0 |
| rclone `rcd` + web GUIs | rclone's HTTP API with `rclone-webui-react` or third-party UIs | as rclone | as rclone | a second app beside SFE, its own sign-in |
| Syncthing | continuous P2P sync between devices running it (MPL-2.0) | yes | none: no cloud, no SFTP/FTP | no: both ends must run Syncthing |
| rsync (+ web UIs) | one-way by delta over SSH or locally | no | local, SSH only | no: no cloud; Windows needs Cygwin/WSL; web UIs are thin and unmaintained |
| FreeFileSync, Unison | desktop sync (mirror / update / two-way; Unison two-way) | yes | local, SFTP/FTP (FFS), SSH (Unison) | desktop tools, not a server library |

### rclone in more detail (the only real alternative)

- **For it:** mature one-way sync, every provider SFE has (Dropbox, Google Drive, WebDAV, Nextcloud, SFTP, FTP);
  `--dry-run`, `--backup-dir`, `--max-delete`, `--track-renames`, checksums; JSON progress through `rc`.
- **Against, for SFE:**
  - Credentials: SFE keeps its connections' tokens protected per account ([connections](connections.md)); rclone
    wants its own config (an `rclone.conf` or `:backend,token=…:` strings per run), refreshed tokens written back by
    rclone, not SFE.
  - It doesn't know SFE's rules: rights and folder rules per item, protected places and the work folder, `.sfe-partial`
    names, the library's trash and previous versions, the connections' gates and write limits, `OutboundPolicy`
    (private addresses), certificates and host keys pinned by SFE (FTP, SFTP).
  - Tags and the index don't follow (transfers carry tags and index each arriving file); the change feed isn't told.
  - One more binary to ship, update and trust in every package (zip, AppImage, Docker), like ffmpeg but with network
    access and credentials; its errors would need mapping to SFE's problems and notifications.
- Using rclone only for the comparison and SFE for the copies gains little: listing is the part SFE already does
  (paged walks, the connection index), and the comparison rules are short.

### Syncthing, rsync

- Syncthing solves another problem (devices kept in step continuously, both running it); a user wanting that runs it
  next to SFE on the library's folders. Its ideas worth keeping: ignore patterns (`.stignore`), versioning of replaced
  files, and refusing to sync a folder whose root marker vanished (an unmounted disk read as "everything deleted").
- rsync's delta transfer only helps over SSH with rsync at both ends; none of SFE's providers but SFTP has a shell,
  and SFTP servers often have no rsync. Its web UIs are small wrappers around a command line.

## Taken for 7.2 (design inputs)

- **Modes:** *copy changes* (new and changed files, nothing deleted) and *mirror* (also deletes at the target what the
  source no longer has), as planned; two-way stays out (rclone's bisync shows its cost: saved listings, conflict
  rules, lock files, recovery after a broken run).
- **Deletes last, and only after a full source walk:** a run whose source listing failed anywhere (a folder unreadable,
  a connection signed out, a page cursor refused) deletes nothing (rclone's default `--delete-after`).
- **Delete guards:** a mirror run stops before deleting when it would delete more than a threshold (rclone
  `--max-delete`; a share of the target, e.g. 50 %, plus a count), and when the source root is missing or empty while
  the job's last run saw files (Syncthing's folder marker): the classic "disk not mounted, target wiped".
- **Deleted and replaced files go to a trash:** the library's trash, a connection's own trash; a target connection
  without a trash (WebDAV, SFTP, FTP: [connection-trash](connection-trash.md)) deletes for good, so the job says so
  when saved and mirror on it needs an explicit tick (rclone's `--backup-dir` is the same idea).
- **Dry run first:** the same walk and comparison, writing nothing, listing what would be copied, replaced and deleted
  (paged, kept with the run like a log; never all in memory).
- **Comparing files:** size first; then the content hash when both sides give the same kind (`ContentHashes`);
  dates are unreliable across SFE's places: Dropbox lists `server_modified` (the upload time), plain WebDAV servers
  ignore `X-OC-MTime`, FTP servers without `MFMT` keep the upload time, FAT has 2 s steps. So the job **keeps a record
  of what it wrote** (path, source size + date + hash, target size + date after writing) and compares the source with
  that record, and the target with what was written: a target changed since is a conflict to report, not overwrite
  silently. This is the core of rclone bisync and Syncthing's index, in one direction only.
- **Renames:** not tracked at first (a rename = a copy and, in mirror, a delete); rclone's `--track-renames` (by
  hash) is a later option where both sides have hashes.
- **Exclusions:** name patterns per job (Syncthing / rclone filters), plus SFE's own: the work folder, partial files,
  protected places, items the job's account may not read.
- **Running:** the transfer machinery as is (`TransferRun` walk, streaming, verification, retries, gates, rights per
  item, tags); one run of a job at a time; a schedule (`CanSchedule`, today excluding `Transfer`), its history and
  failures in the notification centre (7.2b).
- **Scale:** both sides walked folder by folder in pages; a folder's two listings compared in memory (bounded by one
  folder, as rclone does), the record read per folder from the database, never the whole tree.

## Sources

- rclone: [bisync](https://rclone.org/bisync/),
  [v1.71.0 release (bisync stable)](https://forum.rclone.org/t/rclone-v1-71-0-release/52322), [GUI](https://rclone.org/gui/), [rclone-webui-react](https://github.com/rclone/rclone-webui-react).
- Syncthing, rsync, FreeFileSync, Unison: their documentation, as known at the time of writing.

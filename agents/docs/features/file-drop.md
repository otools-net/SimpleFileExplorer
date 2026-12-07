# Links that receive files ("file drop")

Code: Core `Data/Entities/Access/PublicShareKind.Drop`, `PublicShare.Drop*` columns (migration `PublicShareDrops`,
both folders), `Access/Sharing/` `DropNews` (+ `DropNewsItem`), `DropArrivals`, `PublicShareGuests.DroppedAsync` /
`CountDropAsync`, `PublicShareRules.DropError`, `ShareOptions.MaxDropMegabytes`; `Files/ChunkedUploads/UploadInfo.ShareId`,
`Uploads.OfShare`; Api `Endpoints/Sharing/` `SharedEndpoints.Drop`, `SharedDrops`, `DropAccess`, `DropAnswer` /
`DropOutcome`, `DropChunk`, `SharedDropStart`, `SharedUpload`, `SharedUse` (`SharedGate.PassedAsync(…, use)`),
`ShareTargets.Drop`; `ChangeFeed` `received` event (`DropSignal`); `SharedLimits.Drop` / `DropChunks`. Client
`share/share-drop.ts` (`ShareDrop`), `share-drop.component.*`, `share-drop-texts.ts`; `sharing/share-form.ts`
(`uploadOnly`, `dropMegabytes`, `fileMegabytes`), the dialog's **Guests can only send files**, `share-status.ts`
`receivedText`; `notifications/drop-notices.ts` (`DropNotices`, asked by `ChangeFeed`). Tests:
`Sharing/SharedDropTests`, `SharedDropSecurityTests`, `SharedDropUpgradeTests`, `share-drop.spec.ts`,
`share-form.spec.ts`, `drop-notices.spec.ts`, e2e `share-drop.spec.ts`; `security-check/shares.sh` (114 checks passed, 2026-12-06). Docs:
`docs/user-guide/sharing.md#receiving-files`. Step A2.1 of the feature epic (2026-12-06). Threats:
[public-shares-security](public-shares-security.md). Clean room: built from SFE's uploads and shares only.

## Decisions

- **A kind, not an option column:** `Kind = Drop` (a folder target), so every reading route refuses it by kind
  (`SharedUse.Read` in `SharedGate`) and `SharedScope.Resolve` answers null for it (defence in depth). The dialog
  shows it as an option of a folder link, chosen when the link is made; it can't be turned on or off later (make
  another link). `AllowDownload`, `ShowSubfolders`, `DownloadLimit` are stored off.
- **New columns nullable** (`DropLimit`, `DropFileLimit`, `DroppedBytes`, `DroppedFiles`, `DropsTold`, `LastDropped`):
  SQLite adds only nullable columns; counters read `?? 0`.
- **Sizes:** a drop link always has a total (`DropLimit`, bytes; default 1 GB or the space's maximum when smaller),
  within `Shares:MaxDropMegabytes` (10 240 by default, 0 = none, ≤ 1 048 576); a largest file is optional and ≤ the
  total; the space's `Files:Uploads:MaxFileSizeMegabytes` also applies. The summary gives guests the largest file
  (`maxFileBytes`), never what is left of the total (it would tell what others sent).
- **Flat:** one file name per upload, no folders (a dropped folder is sent file by file by name); names are checked
  with Windows' rules on every system (`FileNames.Check(portable: true)`) and 8.3 short names (`~digit`) are refused,
  so no name can mean a file that is there.
- **Clashes kept as both** (`ConflictChoice.KeepBoth`); the finish answers 204 either way. No `check` route for
  guests.
- **No guest name or message field** (decided): files carry their own names; a free text from strangers would need
  storage, a cap and escaping everywhere it shows, for little use. Can come later.
- **Notification batching:** `DropArrivals` (per space, memory) nudges the owner's feeds once a minute at most
  (`received` event); the browser then takes the news (`POST me/shares/received`, `DropNews.TakeAsync`), which marks
  `DropsTold = DroppedFiles` per link with a compare-and-set, so one tab gets them. One toast per link ("3 files
  arrived through the link “…”.", **Open** goes to the folder). Also asked each time the feed opens (library page
  load, reconnect), so files that came while no page was open are told then. Durable: the counts are on the row.

## How it works

- Routes (`api/v1/shared/{id}/uploads`, pass cookie, `SharedUse.Drop`): `POST` `{name, size, modified}` → 201
  `SharedUpload {id, size, received}`; `PUT /{uploadId}?offset=` (≤ 16 MB, `Content-Digest`) → 200 / 409 with the
  upload; `POST /{uploadId}/finish` → 204; `DELETE /{uploadId}` → 204. Every refusal of the link or of an upload not
  of this link is the one 404 `share-gone`. Others: 400 (name, size, not fully sent), 409 `drop-full`, 413
  `too-large`, 429 (20 unfinished at once per link, a scan running, the lock busy), 507 (drive full).
- **Rights now:** the gate's scope for a drop link also needs `files.upload` at the folder for the owner
  (`SharedScope.MayReceive`), on every request, summary included (a guest page of a paused link says gone);
  `DropAccess` lets uploads land in the link's folder only, as the owner may now; the finish checks again
  (`UploadPlaces`). Making a drop link needs `files.share` and `files.upload` at the folder (400 otherwise).
- **Total:** under one lock per link (`ShareGates` `drop:<id>`, 1 at once), a start adds the finished bytes (read
  from the database, not the 10 s cache) and the sizes of the link's unfinished uploads (`Uploads.OfShare`); the
  finish holds the same lock until the file is counted (`CountDropAsync`, with `CancellationToken.None` once the
  file is in place). At most 10 000 files per link.
- **Partial files:** the parts live in the work folder (`uploads/{id}.part`), never in the target; guests' uploads
  have `OwnerId` null and `ShareId` set, so no account's `files/uploads` route lists or resumes them (only
  `all=true` for `settings.files`); they are swept as every upload (`KeepUnfinishedHours`, 48), which frees their
  room. An ended link's unfinished uploads wait for that sweep.
- **Limits:** `share-drop` 240 starts/finishes/cancels a minute per address; `share-drop-chunks` 4 chunks at once
  per address (32 queued); 8 chunks at once per link (`ShareGates`, 30 s wait).
- Logged as uploads are, by "A guest of share #id".

- **Storage limits:** a guest's file counts against the home folder it lands in ([quotas](quotas.md)); the refusal
  (507) says only that the folder is full.

## Gotchas

- `Uploads.MaxPerOwner` (200) counts guests' uploads of the whole space together (owner null): one busy link can
  make others wait (429) before their own cap of 20.
- `ShareSession.call` reopens on any 404: a chunk of an upload swept under a guest (48 h idle) gets 404 again after
  the reopen, and the page then shows "gone" although the link works. Rare; a reload brings the page back.
- The guest page's `beforeunload` warns while files are being sent; an interrupted upload is not resumed after a
  reload (the guest sends it again; the old part is swept).

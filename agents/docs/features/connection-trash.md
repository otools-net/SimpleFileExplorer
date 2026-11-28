# Trash on connections (analysis, 2026-11-28)

Code today: `ConnectionWriteEndpoints` (delete), `IRemoteStorage.DeleteAsync`, `ProviderCapabilities.OwnTrash`,
`RemoteTransferEndpoint` (a moved source, a replaced target), the delete dialog's `place.ownTrash`. Library trash:
[trash](trash.md), `Trash`, `TrashEntries`. **Status: proposal of step 6.2 of the
[release 2.0 plan](../development/release-2.0-plan.md); the owner reviews it before 6.5.** Nothing below is built
yet; "Decision" lines are the defaults taken until the owner says otherwise.

## Today

- The library's trash lives in the work folder (`.sfe/trash` or the server's data folder): entry row first, then a
  rename on disk, tags and folder rules kept with the entry, restore, purge after `RetentionDays`.
- SMB shares and other network drives are library folders, not connections: they already use SFE's trash.
- A connection's delete goes to the provider's own trash when it has one (`OwnTrash`: Dropbox), with no Undo in SFE;
  the dialog says so. A provider without one would delete **for good**, with the same dialog. Replace (uploads,
  transfers) and a transfer's moved source go the same way as a delete.

## The choices for a provider without a trash

| | A: SFE trash folder on the same storage | B: SFE trash on the server | C: can't be undone |
|---|---|---|---|
| How | rename into `.sfe-trash/{guid}/{name}` at the connection's root | download into the work folder, then delete | delete, the dialog says it is for good |
| Cost of a delete | one rename (no bytes) | every byte through the server | one call |
| Undo / restore | yes (rename back) | yes (upload back) | no |
| Space | the storage's quota until purged | the server's disk | none |
| Seen by others | other clients of the storage see the folder | no | no |
| Fails when | the root is read-only, or the rename crosses mounts | the server's disk is full; large folders take hours | never |

B is ruled out: a delete of a 50 GB folder would stream 50 GB (against [scale](../development/scale.md)). A
and C are both kept, per connection.

**Decision (default):** A, with C when A can't work. A connection without its own trash gets a setting **Keep deleted
items in a trash folder** (on by default for new connections). On: A. Off, or the rename into the trash folder
refused (read-only root, `NotSupported`, a cross-mount error): C for that delete, and the dialog says before
deleting that it can't be undone (the probe is the first rename; a refused one answers `trashUnavailable` per item,
as the library's links do, and the client offers a delete for good).

## Per provider

| Provider | Trash | Restore in SFE | Notes |
|---|---|---|---|
| Dropbox | its own (`OwnTrash`) | no: in Dropbox | as today |
| Google Drive (6.5) | its own (`files.update trashed=true`) | no: in Drive | shared drives: their own trash, needs organiser rights to empty |
| Nextcloud (6.7) | its own (`trashbin` WebDAV endpoint) | no: in Nextcloud | the server's retention applies; plain WebDAV `DELETE` already goes there |
| WebDAV (6.6) | A (`MOVE` into `.sfe-trash`) | yes | `MOVE` is server side; a server refusing it gets C |
| SFTP (6.8) | A (rename) | yes | rename across mounts fails: C for that item |
| FTP / FTPS (6.8) | A (`RNFR` / `RNTO`) | yes | some servers refuse renames of folders: C for that item |

Restoring from a provider's own trash through SFE (Dropbox `files/restore`, Drive `trashed=false`) is not for 2.0:
it needs a listing of the provider's trash per provider. Undo stays off for those, as today.

## How A works (when built)

- **Where:** `.sfe-trash` at the connection's root folder, a reserved name like `.sfe`: left out of listings,
  searches, the index sync, zips and transfers **at any depth** (two connections may share a storage, one rooted
  inside the other), refused as a name by new folder, rename and uploads.
- **Entries:** a table `ConnectionTrashEntries` beside `Connections` (accounts database): connection, path, name,
  trash name (`{guid}/{name}`), folder or file, size when known, deleted at, deleted by, the library whose folder rules
  and tags it carries (null for none), those rules and tags as JSON (as `TrashEntries`). Both DB providers, migration
  path as usual. Order as the library's: entry first, then the rename; a failed rename removes the entry; a crash
  between leaves an entry the purge finds without its folder and drops.
- **Who sees an entry** (the library's rule): server administrators, whoever deleted it, and those who may delete in
  its parent at the connection (connection access + the library's folder rules of the connection); an entry holding
  folder rules only to the library's `tenant.members`.
- **Retention:** the library's `Files:Trash:RetentionDays` for the library that deleted it, else the server's; the
  existing `TrashPurge` task also purges connection entries (each purge is a provider delete, through the gates);
  Empty trash empties them too.
- **Where shown:** the trash page lists them with a place column (the connection's name); Restore renames back
  (`KeepBoth` on a clash, parent made again), the toast's Undo works as in the library. The sidebar's count includes
  them.
- **Replace and moves:** a replaced file and a transfer's moved source go to the trash folder too, as in the library
  (previous versions of a connection's files are not planned: that needs the text and picture editors on
  connections).
- **Space:** the storage bar of a connection counts the trash folder (it is the provider's space); the trash page
  shows its total per connection when the provider tells sizes.
- **Built by** the first provider step that needs it (6.6 WebDAV), with `FakeProvider` gaining `OwnTrash = false`
  cases; its tests join the shared suite (`FileStoreContract`: `SfeFileStoreCapabilities.Trash` true for such a
  connection, so the delete test checks a `TrashId`).

## Open questions for the owner

1. A for WebDAV / SFTP / FTP, with C as the fallback and a per-connection switch (default on)? Or C only (simpler, no
   folder on the storage)?
2. `.sfe-trash` at the connection's root, visible to other clients of the storage: acceptable, or a name of the
   owner's choosing per connection?
3. Restore from Dropbox's / Drive's own trash inside SFE: after 2.0 (default), or wanted for 2.0?

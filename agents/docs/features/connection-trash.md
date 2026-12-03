# Trash on connections

Code: `ConnectionWriteEndpoints` (delete), `IRemoteStorage.DeleteAsync`, `ProviderCapabilities.OwnTrash`,
`RemoteTransferEndpoint` (a moved source, a replaced target), the delete dialog's `place.ownTrash`. Library trash:
[trash](trash.md). Analysis of step 6.2 of the release 2.0 plan (in git history), decided by the owner on
2026-11-28; restoring from a provider's trash is an open point of [after-2.0-plan](../development/after-2.0-plan.md).

## Today

- The library's trash lives in the work folder (`.sfe/trash` or the server's data folder): entry row first, then a
  rename on disk, tags and folder rules kept with the entry, restore, purge after `RetentionDays`.
- SMB shares and other network drives are library folders, not connections: they already use SFE's trash.
- A connection's delete goes to the provider's own trash when it has one (`OwnTrash`: Dropbox), with no Undo in SFE;
  the dialog says so. Replace (uploads, transfers) and a transfer's moved source go the same way as a delete.

## Decision (owner, 2026-11-28)

- **A provider without its own trash deletes for good** (WebDAV, SFTP, FTP / FTPS): no SFE trash for connections,
  no folder of SFE's on the storage. The delete dialog says before deleting that it can't be undone (`place.ownTrash`
  false). Default taken: replaces and the moved sources of transfers into or out of such a connection are warned of
  the same way (the transfer dialog once).
- **A provider with its own trash keeps it** (Dropbox, Google Drive, Nextcloud): undone there, not in SFE.
- **Restoring from a provider's own trash inside SFE** (Dropbox `files/restore`, Drive `trashed=false`): after 2.0.

## Per provider

| Provider | Deletes go | Notes |
|---|---|---|
| Dropbox | its own trash (`OwnTrash`) | as today |
| Google Drive (6.5) | its own trash (`files.update trashed=true`) | shared drives have their own; emptying needs organiser rights |
| Nextcloud (6.7) | its own trash (`OwnTrash`) | WebDAV `DELETE` goes to its `trashbin`; its retention applies ([nextcloud](nextcloud.md)) |
| WebDAV (6.6) | for good | the dialog says so ([webdav](webdav.md)) |
| SFTP, FTP / FTPS (6.8) | for good | the dialog says so |

## For the provider steps

- A provider without a trash sets `OwnTrash = false`; nothing else changes on the server: `DeleteAsync` deletes.
- The client's `SfeFileStoreCapabilities` then has `Trash` and `OwnTrash` both false: the shared suite's
  `ItemsAreDeletedIntoATrashOrForGood` (`FileStoreContract`, since 6.6) checks such a store answers `Done` with no
  `TrashId`.
- The delete dialog says "This can't be undone." (`place-files.spec.ts`). Not built yet: the replace and move-source
  warning of transfers.

## Options weighed (not chosen)

- **A trash folder on the storage** (`.sfe-trash` at the connection's root, deletes renamed into it, entries in a
  table, restore and Undo): cheap (one rename) but seen by every other client of the storage, using its quota, and
  failing on read-only roots or renames across mounts. Not chosen: a later idea if owners ask for Undo there.
- **A trash on the SFE server** (download, then delete): ruled out, a delete of a large folder would stream every byte
  through the server ([scale](../development/scale.md)).

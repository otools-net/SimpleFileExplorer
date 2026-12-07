# Storage limits (quotas)

Code: Core `Access/Quotas/` (`StorageQuotas`: the server's book, `QuotaLedger` per space in memory, `QuotaHomes`,
`QuotaAccount`, `QuotaTimings`), `Files/Quotas/` (`SpaceQuotas` per space, `IQuotaBook`, `QuotaRoom`, `QuotaRefusal`),
entity `Data/Entities/Access/StorageQuota.cs`, `Tenant.DefaultQuotaMegabytes` (migration `StorageQuotas`, both
folders); Api `QuotaCountWorker` (one per space), `Endpoints/UserAccounts/QuotaEndpoints.cs` (+ `QuotaContracts`),
`HomeFolderEndpoints.LimitedAsync`, `DavQuotas`; client `access/quotas/` (`AccountQuotaComponent`,
`SpaceQuotasComponent`, `quota-parts.ts`, `styles/quotas.css` linked with them), `library/sidebar/storage-bar` (`homeUsage`,
`StoragePlace`), `files/uploads/chunk-digest.ts` (`isRefusedChunk`: 507 final). Tests: `Accounts/Quotas/`
(`QuotaUsageTests`, `QuotaLimitTests`, `QuotaUpgradeTests`, `QuotaTestBase`), `NetworkDrive/DavQuotaTests`,
`Sharing/SharedDropQuotaTests`, `access/quotas/quotas.spec.ts`, `storage-bar.component.spec.ts`,
`storage-texts.spec.ts`, `uploads.spec.ts`; e2e `quotas.spec.ts`. Docs: `docs/administration/spaces-and-accounts.md#storage-limits`,
`docs/user-guide/browsing.md#storage-limit`. Step F5 of the feature epic (2026-12-07). Clean room: built from SFE's
own code and the behaviour described in the epic.

## Decisions (2026-12-07)

- **Usage is counted per home folder**, not per owner of uploads: the bytes the index has below each account's home
  folder ([home-folder](home-folder.md): own choice, else the group's default). Files have no owner in SFE, the index
  already has every size, and "your home folder holds 9 GB" is what a user understands. Consequences, told in the
  docs: only the home folder counts (folders an account may write in elsewhere don't), whoever writes there (an
  administrator, a guest of a drop link) is counted against that folder, and a home folder inside another's counts
  for both.
- **An account with a limit keeps its home folder** (`PUT`/`DELETE me/home-folder` → 409 `quota-home`): choosing
  another folder would leave the limit behind. Administrators move it with the group's default, or lift the limit.
- **Default per space** (`Tenants.DefaultQuotaMegabytes`, null or 0 = none), not per group: one field above the
  accounts list. An account's own limit (`StorageQuotas.LimitMegabytes`): null follows the default, **0 is no
  limit**. Megabytes in the API, gigabytes typed in the client.
- **The trash doesn't count**: a trashed file's index row goes, so deleting frees room at once. Previous versions,
  partial files (`.sfe-partial`) and upload parts (work folder) aren't in the index either. Restores are not checked
  (they may go past the limit; the next write is refused).
- **Drop links** count against the home folder the file lands in (the link owner's when the folder is in their home);
  the guest's refusal never names the folder or its room (`UploadChunkResult.OverQuota` → `SharedDrops.GuestMessage`).
- **Rights:** none new. Setting limits and reading everyone's use: `tenant.members` (space administrators, server
  administrators with `tenant=`, as the other `access/` routes). One's own: `GET me/quota` with `library.browse`
  (visitors get all nulls).
- Files not indexed yet (outside SFE, no scan since) don't count until a scan or **Count again**.

## How it works

- `StorageQuotas` (root singleton, `IQuotaBook`) keeps per space a `QuotaLedger`: the space's accounts (members of its
  groups and those with an own home there) with home, limit, last count (`CountedBytes` of `CountedPath`) and `Added`
  (what SFE wrote since the count began). Read in five queries whatever the number of accounts, again when
  `AccessChanges.Version` moves (accounts, groups; `HomeFolderService` now counts its changes there too), when a limit
  or the default is set, or after `QuotaTimings.Reload` (1 minute). Nothing per file or per folder in memory.
- **Counting:** `SpaceQuotas.CountAsync(home)` = `SUM(Size)` of `Files` `InTree` of the home (one query; never at
  request time). `QuotaCountWorker` (per space, polls every `Quiet / 2`, at most 1 s) counts what `Due` gives, one
  folder at a time, and stores it (`StorageQuotas.CountedAsync`, row made on first use; a row made at the same moment
  by `SetLimitAsync` is retried once).
- **What makes a home due:** never counted, or its home moved (`CountedPath` ≠ home), or `CountedAt` null (Count again,
  which nulls them in the database first: a restart goes on with those left); any folder SFE changes
  (`LibraryBrowser.FolderChanged`, raised by every write path: uploads, file operations, jobs, trash, restores,
  WebDAV, editors, transfers) marks the homes holding it, counted after `Quiet` (2 s) without change or `MaxWait`
  (30 s); homes *below* the changed folder only when they no longer exist (`OnlyIfGone`: a home deleted or moved);
  a scan's end (`TaskEndings`) marks the homes it overlaps.
- **Between counts:** the write paths that check limits also tell what they wrote (`SpaceQuotas.Wrote`, negative for
  a smaller replacement): upload finish (before the record goes, so the bytes are never in neither), WebDAV placing,
  copies, moves into a limited home, transfers. A count takes off the `Added` it began with (`QuotaCount.Added`):
  a write between the index row and `Wrote` is counted twice until the next count, never zero times.
- **Checks** (`SpaceQuotas.RefusalAsync(fullPath, bytes, exceptUpload)`): for every limited home holding the path,
  `limit − used − reserved < bytes` refuses, reserved = the whole declared size of unfinished uploads into it (their
  parts live in the work folder). Where:
  - upload start, under `SpaceQuotas.HoldAsync` (one per space) with the record's creation: two starts can't take the
    same room; 507 with the message;
  - each chunk (`UploadChunks`, the upload itself excepted): a lowered limit or other writes stop it; 507, and the
    client doesn't retry (`isRefusedChunk`);
  - WebDAV PUT before reading (declared length), every 64 MB while reading and once at the end; a file written over
    counts only what it adds; `StreamedStatus.NoRoom` → 507;
  - copies (`JobCopies`, the size measured for the free space), moves (`JobMoves`: measured only when the destination
    is in a limited home that doesn't already hold the source), extractions (`JobExtractions.QuotaCheck`, the room
    read at the start, each entry added), zips (the index's upper bound), transfers into the library
    (`LibraryTransferEndpoint.BeginWriteAsync`), editor saves (`FileContent`, `OverwriteStatus.OverQuota` → 507).
- **WebDAV quota properties** (`DavQuotas`): in a limited home, `quota-used-bytes` = what it holds and
  `quota-available-bytes` = the room left, or the volume's when that is less.
- **Client:** the storage bar shows the home folder against its limit while the folder shown is in it (`me/quota`,
  read beside the disk; the disk elsewhere). Accounts page: the default and **Count again** (`SpaceQuotasComponent`),
  each row's use (session's space only). Account editor: `sfe-account-quota` per space of an existing account in a
  group there, saved after the account (`saveQuotas`; an invalid size keeps the sheet open).

## Gotchas

- A test of usage needs files indexed: files made on the disk count only after a scan (`QuotaUsageTests`).
- A reload of the ledger (`Load`) takes the counts from the database, but `Added` from memory: a count stored in
  memory between the reload's read and its `Load` was lost (used = old count + the writes less what the count
  took), and a lowered limit let a chunk through (`QuotaLimitTests` flake, 2026-12-07). `Load` keeps a count whose
  number (`QuotaAccount.CountNumber`) is above `CountsDone` taken before the read (`QuotaLedgerTests`).
- The SQLite upgrade test keeps the first server alive while it drops the table: its worker logs failures meanwhile.
- `QuotaRefusal.Message` sizes are invariant-culture ("768 KB is left"); the tests read them.
- e2e (`quotas.spec.ts`): each test makes its own account (a home folder is per account, the projects run at once),
  a server administrator: a new member of the Administrators group got no upload button there (not looked into).
  The refused upload's 507 is allowed in the guard (`allowedErrors`).
- Bundle: the access parts are lazy; the storage bar's part is ~2 kB of the first download (943.9 kB on 2026-12-07).

## Not done

- No notice to the account when its home folder is nearly full (the bar turns orange at 85 %, red at 95 %).
- Restores from the trash, previous versions restored, and renames into another home are not checked.

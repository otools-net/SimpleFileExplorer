# Duplicates

Code: `src/Sfe.Core/FileTracking/` (`DuplicateFinder`, `DuplicateRemover`, `FileIdentity`),
`src/Sfe.Core/Indexing/FileFingerprint.cs`; client `src/app/tracking/` (`duplicates-panel.component.ts`).

- Group by `(Size, Sha1)` on `IX_Files_Size_Sha1`; keep the query shape (no `InTree` for the whole library, order
  `Size DESC, Sha1 DESC`) for SQLite's covering index plan.
- The fingerprint (`FileFingerprint`, version 2 since 2.0) is XxHash128 of the first and last MB and the size,
  written `2:` + 32 hex (34 chars, fits the old `Sha1` column, name kept). Version 1 (SHA-1 of the first MB, 40 hex,
  no prefix) is cleared from `Files` by the SQL Server migration `FingerprintsV2` and on SQLite at each start
  (`OldFingerprints`: two ranges of the `Sha1` index, nothing read once done); `FileFingerprint.IsCurrent` tells
  them apart (the indexer makes a non-current one again).
- Pages by key (`after` cursor, no `OFFSET`).
- `DuplicateRemover` must keep the byte comparison (`FileIdentity.SameContentAsync`) and the same-file refusal
  (`FileIdentity.SameFile`: links in every segment, volume/file id on Windows); order merge tags → trash.
- `RemoveSimilarAsync` (similar pictures, [similar-pictures](similar-pictures.md)) is the same without the byte
  comparison; its route checks that the last comparison grouped the two pictures.
- Removing goes through the trash ([trash.md](trash.md)), holding the scan gate: `Trash.MoveInAsync` (row out, the
  copy's own tags into `TrashTags`, entry owned by the caller's `FileActor`), or `DeleteForGoodAsync` when
  `Files:DeletePermanently` (`DuplicateResults.RemovesPermanently` tells the client). The route answers `trashId`.
- A restore gives the copy its own tags back; the tags merged into the kept copy stay there. The kept copy takes the
  removed one's rating only when it has none, and the favourites of both copies (union by account:
  [favourites-and-ratings](favourites-and-ratings.md)).
- Client: Undo in the toast restores (`api.restoreFromTrash`); a dissolved group is `[hidden]`, not dropped, so the
  Undo can bring it back (`restored` output, summary counted back).

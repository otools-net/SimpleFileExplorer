# Missing files and relink

Code: `src/Sfe.Core/FileTracking/` (`MissingFileRecorder`, `RelinkService`), entities in `Data/Entities/MissingFiles/`;
client `src/app/tracking/`.

- The indexer never deletes a file with tags, a rating or favourites outright: `MissingFileRecorder` (static, avoids a
  DI cycle RelinkService → TagService → DirectoryIndexer) copies it to `MissingFiles` (with `Rating`),
  `MissingFileTags` and `MissingFileFavourites` in the delete's transaction; a relink gives the tags and each
  account's favourite back, and the rating unless the target has one ([favourites-and-ratings](favourites-and-ratings.md)).
- Texts call them "files with tags, a rating or favourites" / "missing files", never "tagged files" (QW3.6); the
  setting `Relink:Enabled` shows as **Keep the tags, ratings and favourites of moved files**.
- Matching runs once per scan after `IndexAsync`.
- Auto-relink: single candidate (size + `Sha1`, or name/ext/size/mtime without a current fingerprint) registered *after* the
  original `RegisterTime`, same name breaks ties; the thumbnail/trickplay cache moves with it.
- Tests: "registered after" ordering needs separate scans (one scan is parallel); junctions/hard links with
  `cmd /c mklink /J|/H` ([testing-backend.md](../development/testing-backend.md)).
- `MissingFiles.Sha1` keeps the fingerprint the file had when it went missing: one of before 2.0 (no `2:`) can't be
  made again (the file is gone), so it is never compared (`FileFingerprint.IsCurrent`): such a file goes by name.

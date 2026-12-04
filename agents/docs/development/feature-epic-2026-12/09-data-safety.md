# 9. Data safety

Research items G1, G2 ([research](../feature-research-2026-12.md)). Spacedrive is Apache-2.0 (may be read); the
others are behaviour only ([clean-room](../clean-room.md)). Every step also follows the list in the
[README](README.md).

## G1. Integrity check (bit rot) — M

- [ ] **G1.1 Full-content hash** per file (XxHash128, already the project's choice, or BLAKE3), stored once
  (migration), filled by a slow, resumable, speed-limited task; today's fingerprint reads only parts of the file.
- [ ] **G1.2 Check task** re-reading files on a schedule: content changed while date and size did not → reported;
  pictures/videos that no longer decode (ffprobe) → reported.
- [ ] **G1.3 Report page** with the damaged files and where another copy exists (duplicates). Docs.

## G2. Offline drives stay searchable — M/L

- [ ] **G2.1 "May be offline" flag** per library root/space; scans skip, never remove, a root not reachable; nothing
  reported missing.
- [ ] **G2.2 Shown**: listings and viewers say "this drive is not connected"; search marks offline results;
  thumbnails kept in the cache. Docs.

# 8. Search and organisation

Research items D1, D5, D7, D6, D3 ([research](../feature-research-2026-12.md)). D2 and D4 are quick wins
([01](01-quick-wins.md)). Seen in PhotoPrism, Immich, TagSpaces, Nextcloud (AGPL: clean room), Everything, WizTree
(closed: behaviour only) ([clean-room](../clean-room.md)). Every step also follows the list in the
[README](README.md).

## D1. Filter panel and autocomplete — M

- [x] **D1.1 Suggest endpoint.** `GET api/search/suggest?q=` : tags by prefix, term names, folders by prefix
  (capped, indexed prefix queries only).
- [x] **D1.2 Autocomplete** in the search box (keys, phones).
- [x] **D1.3 Filter panel** writing the existing query language (type, date, size, resolution, duration, tags; later
  rating, camera, place); the server does not change.
- [x] **D1.4 Facet counts** on demand for the current query, capped and with a timeout, skipped above a threshold.

D1 done 2026-12-07 ([search-filters](../../features/search-filters.md); `5f741b58`…`3565e213`, no migration, search
SQL unchanged): `GET search/suggest` (term names and fixed values, tags with `tags.view`, artists and extensions by
one index seek per value, folders by name; 10 per kind, 2 s; own `suggest` limit 300/min; **cameras, albums and
genres not suggested: no index**) — prefix `LIKE 'x%'` on SQLite/SQL Server, a range to `x` + U+FFFF plus `ILIKE`
on PostgreSQL; folder suggestions open the folder; `GET search/facets` (kinds from the extension groups, top 10
extensions, years taken, top 10 tags; nothing counted above 10 000 matches or after 5 s); autocomplete loaded on the
first keystroke; the filter panel writes and reads back only its own forms (other terms kept in place; top-level
commas not read), docked right above 760 px, a bottom sheet on phones; **no "date modified"** (the query language
has no term for it); **Filters…** in the folder's ⋯ menu. +6.6 kB first download (959.2 kB; 2.4 kB of it CSS that
could move to a later style bundle). Seen: the docs-screenshot `searchBox` scene opens `/dashboard` (no search box).

## D5. Storage analyser (treemap) — M

- [ ] **D5.1 Folder totals** stored per folder at scan time (check `IndexedFolderStats`, it may already hold them).
- [ ] **D5.2 Treemap page** drawn on canvas in a lazy chunk, drill-down, coloured by type, "Open folder" and
  "Biggest files here". Read the `dataviz` skill first.

## D7. Tags that travel with the files (XMP sidecars) — M

- [ ] **D7.1 Export task** (opt-in per space, never writing without being asked): tags, ratings, descriptions into
  `name.ext.xmp` sidecars; hierarchical tags as `lr:hierarchicalSubject`. Written from the XMP specification.
- [ ] **D7.2 Import at scan time** of sidecar and embedded keywords (after B1.1), conflict rules (newest wins, or SFE
  wins: decide), dry run.

## D6. Workflows: rules on new files — L

- [ ] **D6.0 Design note**: triggers, filters (search language on one file), actions, run-as-author rights, dry run,
  run log, limits; owner reads it.
- [ ] **D6.1 Engine** on the task system; triggers from uploads, the change feed and scans; filter evaluation on a
  single file.
- [ ] **D6.2 Actions** reusing file jobs (move/copy/rename by pattern with `{taken:yyyy}` after B1, tag, compress,
  notify); undo, trash and partial-file rules kept.
- [ ] **D6.3 Webhook action** (after F7) with outbound limits.
- [ ] **D6.4 UI**: rules page, dry run, run log. Docs.

## D3. Full-text search inside documents — L

- [ ] **D3.1 Extraction** at scan time, size-capped per file: text, Markdown, subtitles, PDF (PdfPig, Apache-2.0),
  DOCX/ODT (Open XML SDK, MIT), EPUB.
- [ ] **D3.2 Index.** Lucene.NET (Apache-2.0) in the work folder, the same on all three databases; updated with the
  scan and change feed; rebuild task.
- [ ] **D3.3 `text:` term** combined with the others by file id; snippets in results. Docs.

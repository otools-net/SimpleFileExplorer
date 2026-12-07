# 10. Local machine learning, languages

Research items B6 and E9 ([research](../feature-research-2026-12.md)). Immich, PhotoPrism and LibrePhotos are
AGPL: their code, pipelines and model choices are not read; models are picked from their own model cards and
licences ([clean-room](../clean-room.md)). Every step also follows the list in the [README](README.md).

## ~~B6. OCR, smart search, faces~~ — not built (owner, 2026-12-07)

Dropped from the plan by the owner on 2026-12-07; the steps below stay as a record of what it would take.

- [ ] **B6.0 Owner's go and design note** (owner, 2026-12-04: last in the plan, nothing decided about how it is
  built; do not start without a new go): worth the weight? Models downloaded by the administrator (button with
  checksum, or files placed by hand), never shipped in the image; off by default; Raspberry Pi installs keep it off.
  Each model's licence checked (refuse non-commercial or research-only).
- [ ] **B6.1 Worker.** An optional "SFE ML" worker: ONNX Runtime (MIT) on CPU (DirectML/CUDA/ROCm optional), own
  queue and schedule, batches, pauses under load.
- [ ] **B6.2 OCR first.** Text from pictures and scanned PDFs into D3's full-text index (so after D3).
- [ ] **B6.3 CLIP search.** Embeddings per picture; vector search: pgvector on PostgreSQL, an in-process HNSW index
  file in the work folder on SQLite/SQL Server (one design for three providers is the hard part).
- [ ] **B6.4 Faces** (per space, off by default, privacy note): detection, embeddings, clusters, naming, merge/split.

## E9. Languages — M for the first, S after (owner's go first)

The owner's answer of 2026-11-20 was "languages: prepare only" ([after-2.0-plan](../after-2.0-plan.md)).

Owner, 2026-12-04: **English first**; the app and `docs/` stay English until the owner names another language.
Owner, 2026-12-07: no second language yet.

- [ ] **E9.0 Owner**: which second language, docs translated or not, per-language builds or runtime loading.
- [ ] **E9.1 Language setting** per account (browser default), dates and numbers in the user's locale.
- [ ] **E9.2 First translation** of the client texts ([translations](../translations.md)), then server problem
  details and e-mails.
- [ ] **E9.3 Contributor flow**: `.xlf` pull requests or a self-hosted Weblate; docs for translators.

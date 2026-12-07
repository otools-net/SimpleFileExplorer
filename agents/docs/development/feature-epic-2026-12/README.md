# Epic: features from the 2026-12 research

Source: [feature-research-2026-12](../feature-research-2026-12.md) (what each item is, where it was seen, what it
entails). This folder cuts every item there into **steps of one session each**, with checklists, so the work can be
picked up by any session. The item ids (A1, B8…) are the research note's. Delete this folder once the epic is
finished, moving what stays true into the feature notes ([AGENTS.md](../../../../AGENTS.md), "Keeping these notes
current").

## Files, in the order to work them

| # | File | Items | Size |
|---|---|---|---|
| 1 | [01-quick-wins](01-quick-wins.md) | B8 slideshow, D2 saved searches, A4 favourites and ratings, F9 QR code, D4 library health, E3 palette and shortcuts | S–S/M each |
| 2 | [02-sharing](02-sharing.md) | A1 public shares, A2 file drop, A3 collections, A5 descriptions, A6 activity | M–L |
| 3 | [03-protocols-and-sign-in](03-protocols-and-sign-in.md) | F1 WebDAV server, E8 phone backup, F2 OIDC, F3 passkeys, F4 LDAP, F5 quotas, F7 webhooks, F8 metrics | S–L |
| 4 | [04-photo-metadata](04-photo-metadata.md) | B1 EXIF/XMP, B2 timeline, B4 on this day, B3 map | S–L |
| 5 | [05-browsing-and-interface](05-browsing-and-interface.md) | E1 folder tree, E2 details panel, E7 PWA, E5 justified grid, E6 rubber band, E4 two panes, E10–E12 | S–M |
| 6 | [06-pictures-and-formats](06-pictures-and-formats.md) | B7 HEIC/RAW/stacks/office/3D, B5 similar pictures | S–M each |
| 7 | [07-video-music-reading](07-video-music-reading.md) | C1 watched/resume, C2 music, C3 tracks and markers, C4 comics, ~~C5 OPDS, C6 casting~~ (not built) | S–L |
| 8 | [08-search-and-organisation](08-search-and-organisation.md) | D1 filter panel, D5 treemap, D7 XMP sidecars, D6 workflows, D3 full text | M–L |
| 9 | [09-data-safety](09-data-safety.md) | G1 integrity check, G2 offline drives | M–L |
| 10 | [10-local-ml-and-languages](10-local-ml-and-languages.md) | B6 OCR/CLIP/faces, E9 languages | M–XL |

The order follows the research note's "Suggested order": quick wins, then the biggest gaps against competitors
(sharing, WebDAV, OIDC, photo metadata, tree and details panel, PWA), then media depth, then the large projects.
A file's steps may be taken in any order unless a step says **after**.

Started 2026-12-04 on `edge` at `2400fffd` (2.0.0 released; `## Unreleased` heads for 2.1.0). Work already on `edge`
that overlaps: the [media-tools-plan](../media-tools-plan.md) gave SFE an audio player with Play next and the Media
Session API, the item menu in the viewer and a fuller picture editor; its step A.4 (cover picture of audio files) is
the same as B7's "audio cover art" and is done there, not twice.

## How to work this epic

- **A session takes the first unticked step** whose "after" steps are ticked. It ticks the step **in the commit that
  does it**, with a few words worth knowing (a decision, a trap). A step found too big is split here into sub-steps
  before starting.
- **Every feature step ends with this list** (not repeated in the files; a step's own checklist adds to it):
  - [ ] a right for each new action or route ([rights](../../features/rights.md)), route names it
  - [ ] migration path for any schema, setting or cache change, tested on SQLite, SQL Server and PostgreSQL
    ([production-upgrades](../production-upgrades.md), [database](../database.md), [postgres](../postgres.md))
  - [ ] nothing proportional to a folder or the index per request ([scale](../scale.md))
  - [ ] no external URL in the client ([fully-local](../fully-local.md)); heavy code in a lazy chunk
    ([bundle-size](../bundle-size.md))
  - [ ] .NET and client tests; e2e quick set and the area's specs when phones see it
    ([testing](../testing.md), [testing-e2e](../testing-e2e.md)); new .NET tests also on Linux in WSL
  - [ ] OpenAPI baseline updated when routes change ([api-versioning](../api-versioning.md))
  - [ ] texts written with the `user-texts` skill; user docs in `docs/` with screenshots ([user-docs](../user-docs.md))
  - [ ] `CHANGELOG.md` lines under `## Unreleased`
  - [ ] a feature note in `agents/docs/features/` (or the existing one updated) and its index line
  - [ ] new code within the [readability](../readability.md) limits
  - [ ] licences respected ([clean-room](../clean-room.md)): no code from GPL/AGPL projects (Immich, PhotoPrism,
    Stash, TagSpaces, Nextcloud, Jellyfin…), built from behaviour and public specs; each new dependency's licence
    checked and named in the commit
- **Decisions** taken on the way go under "Decisions" below, dated. Questions for the owner go under "Open
  questions"; a step blocked by one is skipped, not guessed.

### Sessions with a coordinator and sub-agents

- At most **3 sub-agents** at a time (owner, 2026-12-05; 2 before), a fresh one per feature (or per step when a
  feature is large). Each works in
  its own worktree: `git worktree add -b epic-<x> <tmp>/sfe-wt-<x> pre-release`, commits there as `dev@otools.net` with
  `claude: <summary>` messages, and never edits this folder, `AGENTS.md` or the indexes the coordinator owns.
- **Never two schema changes to one database at once**: the index database (`SfeDbContext`, per space) and the
  accounts database (`AccessDbContext`) have their own migrations and snapshots, so a batch may hold one step of each,
  never two of the same. Two client-heavy steps in one batch must not touch the same component.
- An agent runs its own tests on its branch (`node agents/tools/tests/run.mjs`; runs share 2 slots machine-wide)
  and ends with a report: commits, checklist items done and left, traps, lines for this plan.
- **Targeted tests while developing (owner, 2026-12-07):** run only the tests of the parts a change touches (the
  changed .NET classes with a filter, the area's client specs, the area's e2e specs, Linux and PostgreSQL for the
  changed classes); the full suites (`run.mjs dotnet`, `web`, the e2e set) only once the feature is finalized. After
  a merge the coordinator runs the feature's affected tests and the generated-file checks, and the full suites once
  per finished feature (or once at the end of a batch).
- **Clean room:** an agent's prompt carries the step's functional description from this folder and the line
  "do not open the source of other projects (`<tmp>/sfe-research/` or online)"; it builds from SFE's code and public
  specifications only ([clean-room](../clean-room.md)).
- The coordinator rebases each branch on `pre-release` (`CHANGELOG.md` conflicts are expected: keep both),
  fast-forwards `pre-release`, ticks the steps here, runs the full suites on the combined `pre-release`, and removes
  the worktree and branch.
- **Branch (owner, 2026-12-07):** the epic's work lives on the local branch **`pre-release`**, not on `edge`: the 221
  commits made on `edge` up to `2fd3987b` were moved there, and `edge` went back to `origin/edge` (`2400fffd`). New
  work from `origin/edge` is merged into `pre-release` before a batch starts. Nothing is pushed unless the owner asks.
- **Agents never run `wsl --shutdown`, `wsl --terminate` or `docker desktop stop`**, even where a tool's README says
  to: the other agent may be using WSL or Docker, and shutting WSL down under a running Docker Desktop crashes its
  WSL integration (2026-12-04). The coordinator shuts both down when the batch is integrated.
- Nothing is pushed unless the owner asks.

## Order of work after the quick wins

Owner, 2026-12-05: after QW3.6 and the fixes found, every item left in the research is worked, the coordinator
writing no code. The queue below is taken from the top; a line starts when its "after" lines are done, its database
is free and an agent slot is free. "DB": the database a step changes (**index** = `SfeDbContext`, **accounts** =
`AccessDbContext`, **–** none).

| # | Step(s) | File | DB | After / owner |
|---|---|---|---|---|
| 0 | ~~QW3.6 favourites that last~~ done | 01 | index | QW3.5 |
| 0 | ~~Fixes: initial bundle back under its warning~~ done | 01 | – | |
| 0 | ~~Fix: Administrators get the write rights (revision 28), line endings~~ done | 01 | – | |
| 0 | ~~Fixes: e2e flakes, `postgres-check/run.sh`, `NG0750`~~ done (2026-12-07 batch: worktree e2e ports, flakes, rename race, kept-files count, scenes) | 01 | – | |
| 1 | ~~A1.0–A1.5 public shares~~ done | 02 | accounts | fixes |
| 1 | ~~F1.0–F1.4 WebDAV server~~ done | 03 | – | fixes |
| 1 | ~~E1 folder tree~~ done | 05 | – | fixes |
| 2 | ~~B1.1–B1.5 photo metadata~~ done | 04 | index | QW3.6 |
| 2 | ~~F2 OIDC and proxy sign-in~~ done | 03 | accounts | A1 |
| 2 | ~~E7 PWA and share target~~ done | 05 | – | |
| 3 | ~~E2 details panel~~ done | 05 | – | B1 |
| 3 | ~~B2 timeline, B4 on this day~~ done | 04 | index | B1 |
| 3 | ~~A2 file drop~~ done | 02 | accounts | A1 |
| 3 | ~~E8 phone backup docs~~ done | 03 | – | F1 |
| 4 | ~~C1 watched state, resume, reading progress~~ done | 07 | index | |
| 4 | ~~B7.1–B7.7 formats~~ done | 06 | – | B1.1 for RAW |
| 4 | ~~Fix: first download back under its warning~~ done 2026-12-06: 979.5 → 926.9 kB (⋮ menu entries and search explanation deferred; NG8021 fixed) | 01 | – | |
| 4 | ~~F3 passkeys~~ done | 03 | accounts | F2 |
| 5 | ~~B5 similar pictures~~ done | 06 | index | |
| 5 | ~~C2 music (C2.1–C2.3)~~ done | 07 | index | |
| 5 | ~~C4 comics~~ done | 07 | – | C1 for C4's progress |
| 5 | ~~D1 filter panel and autocomplete~~ done | 08 | – | |
| 6 | ~~A3 collections~~ done | 02 | index, accounts | A1 |
| 6 | ~~F5 quotas, F7 webhooks~~ done | 03 | accounts | |
| 6 | ~~E5 justified grid, E6 rubber band, E10 branding~~ done | 05 | – | |
| 6 | ~~E13 filter the folder by name (owner, 2026-12-07)~~ done | 05 | – | |
| 7 | ~~A5.1 descriptions, A6 activity~~ done | 02 | index | |
| 7 | ~~F8 health and metrics, F6.1 S3~~ done; F6.3 OneDrive | 03 | – | |
| 7 | ~~H1 Docker image on a newer base~~ done (Ubuntu 26.04, ffmpeg 8.0.1) | 03 | – | |
| – | ~~H2 exposure check for server administrators only~~ not needed (owner, 2026-12-06: a tester signed in as an administrator) | 03 | – | |
| 7 | ~~C3 tracks, chapters, markers~~ done | 07 | index (markers) | |
| 8 | D5 treemap, D7 XMP sidecars | 08 | index | B1 for D7 |
| 8 | F4 LDAP | 03 | accounts | F2 |
| 8 | E4 two panes, E11 accessibility, E12 statistics | 05 | – / index (E12) | |
| 9 | D6 workflows | 08 | accounts or index | F7 |
| 9 | D3 full-text search | 08 | – (Lucene in the work folder) | |
| 9 | B3 map | 04 | index | B1 |
| 10 | G1 integrity, G2 offline drives | 09 | index | |
| – | ~~B6 local ML~~ | 10 | | **not built** (owner, 2026-12-07) |
| – | E9 second language | 10 | | **owner names the language** (2026-12-07: not yet) |
| – | ~~A5.2 comments, C2.4 Subsonic, C6.2 DLNA, F6.2 SMB~~ | 02, 07, 03 | | **not built** (owner, 2026-12-05) |
| – | ~~C5 OPDS catalogue, C6.1 casting~~ | 07 | | **not built** (owner, 2026-12-07) |

## Progress

| File | Done | Left |
|---|---|---|
| 01-quick-wins | QW1–QW6, QW3.5–QW3.6 rework | fixes found on the way, real-phone checks |
| 02-sharing | A1, A2, A3, A5.1, A6 (all built) | – |
| 03-protocols | F1, E8, F2, F3, F5, F6.1, F7, F8, H1 | F4, F6.3 |
| 04-photo-metadata | B1, B2, B4 | B3 |
| 05-browsing | E1, E2, E5, E6, E7, E10, E13 | E4, E11, E12 |
| 06-pictures | B7, B5 (all built) | – |
| 07-video-music | C1, C2, C3, C4 (all built) | – |
| 08-search | D1 | D3, D5, D6, D7 |
| 09 to 10 | 0 | everything (B6 not built; E9 waits for the owner) |

## Decisions

- 2026-12-04 (owner): for this epic, sessions and their agents **commit without asking** (on `edge`, `pre-release` and on
  `epic-*` branches); pushing still needs the owner's word.
- 2026-12-04 (coordinator): favourites and ratings are **per account**, in their own table, not tags (a tag is
  shared by the space; a favourite is personal). A space-wide rating is left for later. **Replaced 2026-12-05.**
- 2026-12-05 (owner): commits not pushed may be undone. Used for unreleased migrations and changelog lines (made
  again in place rather than fixed by later ones); merged history is kept when later work builds on it.
- 2026-12-05 (owner, option D of five weighed): **favourites personal, ratings shared**. The heart stays per account
  (`FileMarks`, favourites only), made as durable as tags; the rating becomes one value per file (`Files.Rating`),
  sortable and ready for photo metadata (D7). The built-in shared **Favorite** tag stays; texts call the heart
  "My favourites". Rejected: everything per account (marks lost where tags are kept, two favourites, no rating sort),
  everything as tags (five exclusive rating tags), both shared (loses personal favourites), removing QW3. Steps
  QW3.5, QW3.6 in [01-quick-wins](01-quick-wins.md).
- 2026-12-04 (coordinator): saved searches are **quick links that hold a query** (one list, one sidebar section,
  same ordering and dashboard), not a second table.
- 2026-12-04 (coordinator): the QR code ships first; mDNS announcement is a separate, opt-in step.

- 2026-12-04 (owner): A1 public shares are **off until an administrator turns them on**, on new and existing
  installs.
- 2026-12-04 (owner): B6 local machine learning stays **at the end of the plan**; nothing is decided about how it
  would be built, so no step of it starts without a new go.
- 2026-12-04 (owner): E9 languages: **English first**. The app and `docs/` stay in English; other languages come
  later, on the texts already marked for translation.

- 2026-12-05 (owner): **not built**: A5.2 comment threads, C2.4 Subsonic API, C6.2 DLNA server, F6.2 SMB (its
  library is LGPL; users mount the share and add it as a library folder instead). They stay ideas in the research.
- 2026-12-05 (owner): B3 map data: a small low-detail world map bundled (public domain), plus an optional detailed
  OpenStreetMap file the administrator adds (attribution shown).

- 2026-12-06 (owner): public shares as designed in [public-shares](../../features/public-shares.md): `files.share`
  for Administrators and Users once a space turns shares on; links may have no expiry (30 days proposed) unless
  the space sets a maximum; `share#<token>` links; no guest video conversion nor direct download address in A1.

- 2026-12-06 (owner): WebDAV server as designed in [webdav-server](../../features/webdav-server.md), except:
  `files.webdav` for **Administrators only** by default, and a folder move that widens access is **allowed** (logged).
  Tokens only; Finder's metadata discarded; hidden items listed.

- 2026-12-06 (owner): the exposure check's `old-ffmpeg` notice stays as is (not softened), and the Docker image is
  **moved to a newer base** later in the plan (step H1 in [03](03-protocols-and-sign-in.md)) rather than given a
  pinned static ffmpeg. Until then it ships Ubuntu 24.04's ffmpeg 6.1.1 (2023, universe). (HEIC works anyway: SFE
  extracts the tiles itself, see B7.1.)

- 2026-12-07 (coordinator): A3 collections get **their own tables** (`Collections`, `CollectionItems` keyed by
  the index's file identity), not a tag with an order and a cover: a tag has no order, no cover and no owner, and
  a collection is personal or shared on its own terms.

- 2026-12-07 (owner): SheetJS CE is **vendored into the repository** (pinned build and its licence), since this
  machine's npm refuses remote tarballs: step B7.4b in [06](06-pictures-and-formats.md).
- 2026-12-07 (owner): **B6 local machine learning is not built.** E9: no second language yet.
- 2026-12-07 (owner): this repository's own git config sets `user.email = dev@otools.net` (the global one is
  personal); `-c user.email=…` on commits is no longer needed.
- **Administrators get the write rights by default** (owner, 2026-12-07): `files.upload` and the other write rights
  of `LibraryRights.cs` go to the built-in Administrators group, given to existing installs by a `since:` revision
  (28: C3 took 27 for `files.markers`). Fix step in [01-quick-wins](01-quick-wins.md); user docs that say "no group has
  them" change with it.
- **Line endings** (owner, 2026-12-07): `* text=auto eol=lf` at the top of `.gitattributes` and the working copies
  renormalised, once the batch running on 2026-12-07 is merged (Git for Windows' `core.autocrlf=true` wrote CRLF on
  every checkout: noise in baselines, `measure.mjs`, generated files).
- **Screenshots wait for the fine-tuning session** (owner, 2026-12-07): once the epic's developments are done, a
  session of fine-tuning, testing and changing some functions follows, and the interface will change in places. Until
  then, retaking the whole screenshot list is not worth it: a step takes only the screenshots of what it adds or
  changes, and out-of-date images elsewhere (the sidebar, `group-editor.png`, the connection images…) wait for that
  session.
- **No WebDAV client-checks step** (owner, 2026-12-07): litmus, Linux clients in Docker, `net use` and request
  replays are not added; the untried apps stay marked in the user guide.

## Open questions (for the owner)

None open.

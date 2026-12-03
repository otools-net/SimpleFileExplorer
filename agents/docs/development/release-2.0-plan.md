# Plan: release 2.0 (the ideas scratchpad)

Source: the owner's ideas scratchpad (claude.ai doc "SimpleFileExplorer — Ideas Scratchpad", IDEA-001 to IDEA-027,
2026-11-16). Each idea was checked against `edge` on 2026-11-20 (many were already partly done), the remaining
questions were answered by the owner, and the ideas were cut here into **steps of one session each**, in order.
Delete this plan once 2.0 is released, moving what stays true into the feature notes (see
[AGENTS.md](../../../AGENTS.md), "Keeping these notes current").

**2.0 = every idea below** (owner's choice). It is the first release without the "alpha" label.

## How to work this plan

- **A session takes the first unticked step** whose dependencies are ticked; steps in the same phase may be taken in
  any order unless "after" says otherwise. Tick it **in the commit that does it**, with a few words worth knowing.
- A step found too big is split into sub-steps here before starting. A decision taken on the way goes under
  "Decisions" below, with its date.
- Each step follows the usual rules: tests ([testing](testing.md)), changelog line, user docs with screenshots
  ([user-docs](user-docs.md)), migration path ([production-upgrades](production-upgrades.md)), a right for every new
  route ([rights](../features/rights.md)), no work proportional to a folder per request ([scale](scale.md)), feature
  note in `agents/docs/features/`.
- **Versions:** merges into `main` before the end keep the 1.x rules (minor for features). The only breaking step
  (8.1, hash v2) is done last, so `2.0.0` is the first version carrying it.

## Progress

Compacted on 2026-12-02: a finished step is one line here, with its note. What each step did is in its feature
note, in `CHANGELOG.md` and in its commit; the full write-ups are in this file's history
(`git show 09791ab5:agents/docs/development/release-2.0-plan.md`).

### Phases 1–7 (done, 2026-11-20 to 2026-11-30)

- [x] **1.1 Connection problem answers read as listings** (IDEA-003):
  [connection-files](../features/connection-files.md)
- [x] **1.2 Canvas permission asked before the work** (IDEA-015): [picture-editor](../features/picture-editor.md)
- [x] **1.3 Partial files marked**, **1.4 Copy progress on the item** (IDEA-013):
  [partial-files](../features/partial-files.md)
- [x] **1.5 Little-used functions made optional** (tag sidebar sections, `AllowedRoots`):
  [tags](../features/tags.md), [tenants](../architecture/tenants.md)
- [x] **2.1 Glossary and writing style** (IDEA-011): [ui-texts](ui-texts.md)
- [x] **2.2 Translation-ready strings**, **2.3 Settings schema**, **2.4–2.8 texts marked and rewritten, area by
  area** (IDEA-010, IDEA-011): [translations](translations.md), [ui-texts](ui-texts.md)
- [x] **2.9 Menus grouped, one action registry** (IDEA-025): [context-menu](../features/context-menu.md)
- [x] **3.1 Shallower administration** (IDEA-002): [admin-page](../features/admin-page.md)
- [x] **3.2 Deep single folder opened directly** (IDEA-027): [folder-access](../features/folder-access.md)
- [x] **3.3 Feature × mode matrix and mode badge** (IDEA-023): [server-modes](../features/server-modes.md)
- [x] **3.4 Used and free space** (IDEA-020): [storage-usage](../features/storage-usage.md)
- [x] **3.5 Changes made outside SFE shown live** (IDEA-007; library and connection folders):
  [change-feed](../features/change-feed.md)
- [x] **3.6 Scan as you go for library folders** (IDEA-008): [indexing](../features/indexing.md)
- [x] **4.1 Merge folders on a clash** (IDEA-016): [move-and-copy](../features/move-and-copy.md)
- [x] **4.2 Previous versions of a file** (IDEA-018): [previous-versions](../features/previous-versions.md)
- [x] **4.3 Uploads at scale** (IDEA-013; sweep and chunk checksums, connection uploads kept across restarts, load
  test): [uploads](../features/uploads.md), [connection-files](../features/connection-files.md)
- [x] **4.4 Ctrl+Z** (IDEA-026): [undo](../features/undo.md)
- [x] **4.5 Notification centre** (IDEA-022): [notifications](../features/notifications.md)
- [x] **4.6 Read-only or writable shown** (listings, Properties and menus, connections):
  [item-access](../features/item-access.md)
- [x] **5.1 Help inside the app** (IDEA-012): [help](../features/help.md)
- [x] **5.2 Getting-started checklist** (IDEA-001): [getting-started](../features/getting-started.md)
- [x] **5.3 Wizards** (IDEA-001; the framework and new space, share a folder, add a connection):
  [wizards](../features/wizards.md)
- [x] **5.4 Home folder** (IDEA-027): [home-folder](../features/home-folder.md)
- [x] **5.5 Dashboard as the start page** (IDEA-019): [dashboard](../features/dashboard.md),
  [recent-files](../features/recent-files.md)
- [x] **6.1 One file API in Sfe.Client** (IDEA-006): [client-library](../features/client-library.md)
- [x] **6.2 Trash on connections: analysis** (IDEA-017): [connection-trash](../features/connection-trash.md)
- [x] **6.3 Generic provider setup**, **6.4 Kinds and levels picked, not typed** (IDEA-009, IDEA-005):
  [connection-providers](../features/connection-providers.md), [connections](../features/connections.md)
- [x] **6.5 Google Drive** (IDEA-009): [google-drive](../features/google-drive.md)
- [x] **6.6 WebDAV**, **6.7 Nextcloud**: [webdav](../features/webdav.md), [nextcloud](../features/nextcloud.md)
- [x] **6.8 SFTP, FTP / FTPS, copies inside a connection that can't copy**: [sftp](../features/sftp.md),
  [ftp](../features/ftp.md), [transfers](../features/transfers.md)
- [x] **7.1 Sync research** (IDEA-021): [sync-research](../features/sync-research.md)
- [x] **7.2 Saved sync jobs** (stored jobs and runs, mirror and dry run, the page, schedules):
  [sync-jobs](../features/sync-jobs.md)

### Phase 8: release 2.0

- [x] **8.0 Tests found missing** (owner, 2026-11-30; ticked 2026-12-04: the `v2.0.0-rc.1` run passed every job,
  `test` with the SQL Server service container and `test-postgres` among them). Done: `sync.spec.ts` (e2e of the sync jobs page), the .NET suite's memory (every test
  server stayed in memory: `TestServerMemoryTests`, [testing-backend](testing-backend.md)), the e2e quick set named
  (`run.mjs quick`, [tests tool](../../tools/tests/README.md)), the e2e failures under load looked at (an open
  point below), SQL Server migrations tested automatically.
- [x] **8.1 Hash v2 (breaking)**: [duplicates](../features/duplicates.md)
- [x] **8.2 Sfe.Client on nuget.org** (packed and checked; publishing waits, see Decisions):
  [client-library](../features/client-library.md)
- [x] **8.3 PostgreSQL** (design note, provider and schema, the suite on it, installing and docs):
  [postgres](postgres.md)
- [x] **8.4 README and 2.0.0** (IDEA-024, S). README without the alpha warning: one-line pitch, highlights,
  Docker quick start, badges (build, version, NuGet, licence), fresh screenshots, link to the in-app help.
  `CHANGELOG.md` `## 2.0.0` with breaking changes called out; version 2.0.0 at the merge into `main`
  ([versioning-and-changelog](versioning-and-changelog.md)). Pre-releases (`-rc.1`) allowed by the build scripts.
  - [x] **8.4a README, changelog, pre-releases** (2026-11-30): README rewritten (pitch, connections and sync
    jobs in the highlights, which it didn't name, Docker first in the quick start, four screenshots of `docs/images/`
    taken 2026-11-27/28, the help inside SFE); badges build, version (git tags), licence: **no NuGet badge** while
    the package isn't on nuget.org (Decisions). `docs/README.md` lists Connections. Changelog: `### Breaking` first
    (fingerprints v2, the package's id). Pre-releases already worked (build scripts, `SemanticVersion`, the image's
    tags); their parts now compare as SemVer says (`rc.9` < `rc.10`), and the note says how to make one.
  - [x] **8.4b 2.0.0** (the owner's go): the whole .NET suite on Linux in WSL (and on PostgreSQL), `<Version>`
    2.0.0 (or `2.0.0-rc.1` first), `## Unreleased` → `## 2.0.0`, `edge` pushed and checked in CI (with 8.0's
    tick: the SQL Server and PostgreSQL jobs), merged into `main`, tag `v2.0.0`. Then this plan is deleted
    (its open points moved to a lasting note, see the top).
    - [x] **8.4b1 `2.0.0-rc.1` on `edge`** (owner, 2026-11-30: a pre-release first; the suites before the bump;
      `edge` pushed, then stop for the owner's look at CI). Linux (WSL) 2550 passed, PostgreSQL 18 2642 passed. The
      runs found: SFTP key tests failing on a Windows checkout with `core.autocrlf` (raw literals took CRLF), the
      Linux tool without a built client (2 tests 404), and recent files misordered after the clock went back (a WSL
      time sync): fixed in the commit before the bump. `## Unreleased` → `## 2.0.0-rc.1`.
    - [x] **8.4b2 `2.0.0`** (owner, 2026-12-04: tag 2.0 from `edge` as it is; `NUGET_PUBLISH` set). The rc.1 tag's
      run passed every job; no code changed since the rc.1 suites, so only the changelog and version tests ran again
      (Windows and WSL). `## 2.0.0` holds what changed since the rc (the package on nuget.org), the rc's section
      kept; merged into `main`, tag `v2.0.0`.

## Handover (read first when resuming)

- **Where it stands (2026-11-30):** the owner chose **`2.0.0-rc.1` first**, both suites before the bump, then
  **push `edge` and stop**. Done: **8.4b1**. Next: **8.4b2**, only after the owner has looked at CI on `edge` and
  says whether to merge and tag the rc or go on to 2.0.0.
- **Resume:** `git status` on `edge`; anything uncommitted belongs to the step named here.

## Decisions

**Package id `Otools.Net.Sfe.Client`** (owner, 2026-11-30): otools.net is the domain under which more applications
and packages will be published, so the client library's nuget.org id starts with it (not `Sfe.Client`); the
release's package files are named after it too. Projects, assemblies and folders keep `Sfe.*`
([namespaces](namespaces.md)).

**No nuget.org before a stable 2.0** (owner, 2026-11-30): the package is published only once a 2.0 version has
proven stable; until then it ships with the release's files only. CI packs and checks it on every run; the push
waits for the owner's switch (variable `NUGET_PUBLISH`) and never takes a pre-release.

**1.87.0 before 2.0** (owner, 2026-11-30): what `edge` had after 7.2b is released as 1.87.0 (the 1.x rules) before
8.1, the breaking step, is committed; 8.1's work in progress was kept apart (a patch) meanwhile, and goes under a
`## To 2.0` heading of `docs/upgrading.md`. `edge` is pushed first and checked in CI by the owner before `main`
and the tag.

**PostgreSQL in 2.0** (owner, 2026-11-30): a third database provider before the release (8.3a–d); the old 8.3
(README and 2.0.0) is now 8.4.

**PostgreSQL design defaults** (2026-11-30, change here if the owner disagrees; [postgres](postgres.md)): lowest
version 15 (14 left support on 2026-11-12); ICU's case-insensitive collation over `citext`, accepting that it treats
names differing only by ignorable characters (zero-width space) as one; searches folding case with ICU (0.6 s per
million names) rather than the database's locale (0.3 s, ASCII only in a `C` database); no moving of existing
installs to PostgreSQL in 2.0. Taken in 8.3b–d: Npgsql EF 10.0.3 (10.0.4 needs EF Core 10.0.15: move them
together later); SFE's backup holds no PostgreSQL data (named, to save with `pg_dump`); CI runs the suite on 18
only (15 checked locally); a space's database `<db>_<slug>` as on SQL Server.

Owner's answers (2026-11-20): 2.0 = everything; connectors Google Drive first; languages: prepare only; sync on SFE
transfers; Trash kept + per-file previous versions; Merge added; hash with size and a new algorithm; dashboard first;
nuget.org public; one path-agnostic client API; connections without their own trash delete for good, restore from a
provider's trash after 2.0 (2026-11-28); watch open folders (disk and connections); **no live Dropbox tests**
(IDEA-004 dropped: recorded/fake tests and e2e mocks stay, testing rules already require tests).

Defaults taken (change here if the owner disagrees): UK English; Windows-Explorer-like menu order; admin pages in
≤3 clicks; XxHash128; notifications kept in the browser (server events pushed, not stored); undo per tab, 20 steps;
dashboard fixed columns; home folder never auto-created; the start page (5.5a) applies only to a fresh first visit to
the address alone (a bookmark, a typed address, a new tab), never to a reload or the app's own links to the top
(2026-11-28); a file's quick link or recent file on the dashboard opens it in its folder (viewer or highlight) through
`reveal(…, fromAnotherPage)` (2026-11-28, was: its folder only); recent files are not tied to the tag history
setting: each account forgets its own (2026-11-28); dashboard layouts (5.5e) are a user setting
(`browse.dashboard`), not a table: the space's value is the administrators' default, with locks and levels for free,
edited only from the dashboard (2026-11-28); the add-a-connection wizard (5.3c) doesn't type a kind's app
key: it would be Dropbox-only code that 6.3 removes, and a setting saved before Finish; it links to the setup page
until 6.3 makes app settings generic (2026-11-28); the home folder (5.4) is not a user setting but its own table
(user, space) with a group column: user settings have no space and a home is a path of one space; a group's default
may name the account (`{user}`) (2026-11-28); menus (2.9): greyed only for the rights of file actions
(Scans and previews…, quick links, Copy full path hidden instead), the selection bar never greyed; scan-as-you-go not recursive, 10 minutes; storage bar
thresholds 85/95 %; sync jobs for administrators only; `AllowedRoots` off (1.5b) means spaces inside `Sfe:Root`
only, not anywhere on the server (2026-11-27); a connection's own `SfeConnectionFiles.CopyAsync` (results at once,
no job) doesn't fall back to a transfer job when its provider can't copy: it still throws `SfeNotSupportedException`,
its doc pointing to `SfeConnection.CopyToAsync` with itself (the store's `CopyAsync` falls back) (2026-11-29).

## Open points (not blocking 2.0)

Kept when this plan is deleted: move them to a lasting note or a new plan.

- **Heavy load tests, once there are resources** (owner, 2026-11-24): uploads of files over 8 GB (100+ GB on a
  scratch disk, library and connections), with the 4.3c tool and a larger size. Not run before: this machine hasn't
  the disk, memory or time for them ([testing](testing.md): 8 GB at most per file).

- **e2e retries on this machine** (2026-11-30): a full local run fails one different test under load each time
  (passing alone). `retries: 1` outside CI would pass them and still name them as flaky; not set without the owner.

- **Sfe.Client on nuget.org, once 2.0 is stable** (owner, 2026-11-30): the owner reserves the prefix `Otools.Net.`
  on nuget.org and sets the repository variable `NUGET_PUBLISH` to `true`; the next release tag publishes. Then the user docs' "Installing it"
  ([client-library](../../../docs/reference/client-library.md#installing-it)) names `dotnet add package` again, and
  a changelog line says so ([client-library note](../features/client-library.md#packaging)).

- **Faster searches on PostgreSQL** (2026-11-30): `%term%` searches scan every name (0.6 s per million); a
  `pg_trgm` GIN index would serve `ILIKE`, at the cost of an extension and a larger index
  ([postgres](postgres.md)). Not before measuring 8.3b's searches on a real library.

- **Moving an install to PostgreSQL** (2026-11-30): from SQLite or SQL Server (accounts, settings, every space's
  index), e.g. a command copying table by table. Not in 2.0 unless the owner asks; today a new install there.

- **Restoring from a provider's own trash inside SFE** (Dropbox, Drive; owner, 2026-11-28): after 2.0. Today it is
  undone at the provider. See [connection-trash](../features/connection-trash.md).

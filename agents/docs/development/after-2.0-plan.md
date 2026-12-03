# Plan: after 2.0 (open points)

What the release-2.0 plan left open when 2.0.0 was tagged (2026-12-04). None blocks a release; each is taken when
the owner asks or the condition named is met. The release-2.0 plan itself, with every step's write-up, is in git
history (`git show 6dcb1134:agents/docs/development/release-2.0-plan.md`).

## Open points

- **Heavy load tests, once there are resources** (owner, 2026-11-24): uploads of files over 8 GB (100+ GB on a
  scratch disk, library and connections), with the 4.3c tool and a larger size. Not run before: this machine hasn't
  the disk, memory or time for them ([testing](testing.md): 8 GB at most per file).
- **e2e retries on this machine** (2026-11-30): a full local run fails one different test under load each time
  (passing alone). `retries: 1` outside CI would pass them and still name them as flaky; not set without the owner.
- **NuGet badge in README** (2026-12-04): 2.0.0 is the first version on nuget.org; README had no NuGet badge while
  the package wasn't there. Add it once the package is listed (README is often being edited by the owner: ask).
- **Faster searches on PostgreSQL** (2026-11-30): `%term%` searches scan every name (0.6 s per million); a
  `pg_trgm` GIN index would serve `ILIKE`, at the cost of an extension and a larger index
  ([postgres](postgres.md)). Not before measuring searches on a real library.
- **Moving an install to PostgreSQL** (2026-11-30): from SQLite or SQL Server (accounts, settings, every space's
  index), e.g. a command copying table by table. Only if the owner asks; today a new install there.
- **Restoring from a provider's own trash inside SFE** (Dropbox, Drive; owner, 2026-11-28). Today it is undone at
  the provider. See [connection-trash](../features/connection-trash.md).

## Decisions kept from 2.0

Still true; change here if the owner disagrees.

**PostgreSQL design defaults** (2026-11-30, [postgres](postgres.md)): lowest version 15; ICU's case-insensitive
collation over `citext`; searches folding case with ICU; Npgsql EF 10.0.3 (10.0.4 needs EF Core 10.0.15: move them
together); SFE's backup holds no PostgreSQL data (`pg_dump`); CI runs the suite on 18 only; a space's database
`<db>_<slug>` as on SQL Server.

Owner's answers (2026-11-20): connectors Google Drive first; languages: prepare only; sync on SFE transfers; Trash
kept + per-file previous versions; nuget.org public; one path-agnostic client API; connections without their own trash
delete for good, restore from a provider's trash later (2026-11-28); watch open folders (disk and connections); **no
live Dropbox tests** (recorded/fake tests and e2e mocks stay).

Defaults taken: UK English; Windows-Explorer-like menu order; admin pages in ≤3 clicks; XxHash128; notifications
kept in the browser (server events pushed, not stored); undo per tab, 20 steps; dashboard fixed columns; home folder
never auto-created; the start page applies only to a fresh first visit to the address alone (a bookmark, a typed
address, a new tab), never to a reload or the app's own links to the top; a file's quick link or recent file on the
dashboard opens it in its folder (viewer or highlight); recent files are not tied to the tag history setting; dashboard
layouts are a user setting (`browse.dashboard`); the home folder is its own table (user, space) with a group column,
a group's default may name the account (`{user}`); menus greyed only for the rights of file actions (Scans and
previews…, quick links, Copy full path hidden instead), the selection bar never greyed; scan-as-you-go not
recursive, 10 minutes; storage bar thresholds 85/95 %; sync jobs for administrators only; `AllowedRoots` off means
spaces inside `Sfe:Root` only; a connection's own `SfeConnectionFiles.CopyAsync` doesn't fall back to a transfer job
when its provider can't copy (it throws `SfeNotSupportedException`; the store's `CopyAsync` falls back).

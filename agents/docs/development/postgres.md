# PostgreSQL: design of the third provider

Code (to come, plan 8.3b–d): `SfeDatabase`, `DatabaseSchema`, `SfeDbContext`, `AccessDbContext`, `RemoteIndexModel`,
`InstalledVersion`, `RemoteTrees`, `RemoteSearchScope`, `SearchPredicateBuilder`, `AuditLogService`; migrations in a
new project `src/Sfe.Core.Postgres`. Measurements: [postgres-check](../../tools/postgres-check/README.md). The two
providers of today: [database](database.md).

Decided on 2026-11-30 from measurements on PostgreSQL 15.20, 17.12 and 18.7 (`postgres:*-alpine` in Docker) with
Npgsql's EF provider 10.0.4. "Default taken" marks a choice the owner may change.

## Package and versions

- `Npgsql.EntityFrameworkCore.PostgreSQL` 10.0.x (the EF 10 line), in `Sfe.Core` next to the two others.
- **Lowest PostgreSQL: 15** (default taken): 14 left support on 2026-11-12; everything below works the same on 15, 17
  and 18. PostgreSQL must have ICU (the official images and every build from 16 on do).
- The account needs `CREATE` on the database (SFE makes its schema and collations); owning it is simplest.

## Configuration and schema

- `Sfe:Database:Provider` = `Postgres`, `ConnectionStrings` as today (`Host=…;Database=…;Username=…;Password=…`).
- **Schema `sfe`, lowercase** (SQL Server's is `SFE`): the collations live in it and are named without a schema, so
  the connection's search path must start with it, and an unquoted `Search Path=SFE` is folded to `sfe`. SFE adds
  `Search Path=sfe` to the connection string when it has none (`NpgsqlConnectionStringBuilder`). Not `public`: from
  15 on only the database's owner may create objects there.
- Table and column names stay as the model has them (`"Files"`, `"FullName"`): quoted, as on SQLite.
- Same string lengths as SQL Server (`varchar(260)` for paths: `PathLengthLimit` is 260 on PostgreSQL too).

## Migrations

- A project **`src/Sfe.Core.Postgres`** holds both contexts' PostgreSQL migrations (`Migrations/`,
  `AccessMigrations/`) and their design-time factories; `UseNpgsql(…, o => o.MigrationsAssembly("Sfe.Core.Postgres"))`.
  EF picks migrations by context type, so one assembly can't hold two providers' migrations of one context; derived
  context types (the other way EF documents) would change every `SfeDbContext` injection. The Api references the
  project so that it ships.
- The first migration of each context is made from today's model (nothing to replay: no install runs on PostgreSQL).
  From then on **a model change adds a migration in both folders** (and keeps SQLite's rule).
- History tables in schema `sfe`, the access context's under its own name, as on SQL Server.
- The model must be the same on every machine: EF 10 refuses `Migrate` when it differs from the snapshot. Hence the
  path collation below, whose definition (not its name) depends on the file system.

## Case: collations

- **`sfe_nocase`**: ICU `und-u-ks-level2`, `deterministic = false`. Every column SQLite marks `NOCASE` (names,
  extensions, tags, accounts, groups, slugs). Measured: unique indexes refuse `A.JPG` next to `a.jpg`; `=` and
  ranges use the index; accent-sensitive and width-insensitive, as SQL Server's `CI_AS`; Unicode case (`É` = `é`,
  where SQLite's `NOCASE` folds ASCII only).
- **`sfe_path`** for full paths: `sfe_nocase`'s definition when SFE's file system ignores case
  (`LibraryPaths.IsCaseInsensitiveFileSystem`, SQLite's rule), else deterministic ICU (`und-x-icu`). Made when the
  database is created: a database moved between systems keeps its first rule (as a SQLite file does).
- **`C`** for `NameKey` (bytes, as `Latin1_General_BIN2`).
- Both SFE collations are made by raw `CREATE COLLATION IF NOT EXISTS` at the top of each context's first migration,
  not `HasCollation`: the two contexts may share a database (the second would fail) and `sfe_path` depends on the
  system.
- **Known difference** (default taken): ICU ignores "ignorable" characters (zero-width space U+200B and the like):
  `'a' = 'a' + U+200B` on PostgreSQL, two names on SQL Server and SQLite. Two such names clash on a unique index
  (Windows paths, tags, accounts). Rare; accepted.
- Rejected: **`citext`** (`lower()` with the database's collation). No ignorable-character issue, but its order is the
  database locale's (glibc ignores punctuation: `a/x` falls outside `['a/', 'a0')`, so folder ranges break), its
  `LIKE` took 0.5–1.1 s per million rows, and it is an extension to create.

## Text search and folder trees

- `LIKE` on a nondeterministic column **fails before 18** ("nondeterministic collations are not supported for LIKE",
  `ILIKE` too); on 18 it works but scans: 1.6 s per million names. EF turns `StartsWith`, `EndsWith` and
  `Contains(string)` into `LIKE`: **never on an `sfe_nocase` / `sfe_path` column** (today: `RemoteTrees`; 8.3c's
  suite finds any other).
- **Searches** (`SearchPredicateBuilder`, `RemoteSearchScope`): `EF.Functions.ILike(EF.Functions.Collate(column,
  "und-x-icu"), pattern, "\\")`: 0.57–0.64 s per million names (no index helps `%term%`, as on the others).
  `COLLATE "default"` took 0.25–0.32 s but folds case by the database's locale (a `C` database: ASCII only), so not
  it. `EscapeLike` works as is (its `[` escape is harmless). Faster later: a `pg_trgm` index (an open point).
- The audit log's `LIKE` (plain columns: case-sensitive on PostgreSQL) becomes `ILIKE` the same way.
- **Below a folder** (`RemoteTrees`, `BelowKey`, and the local index's `SearchPredicateBuilder.InTree`: `LIKE`
  then an equality, about 30 callers, no context passed today: it needs the provider): the SQLite range
  (`>= 'key/' AND < 'key0'`) on the index (4–8 ms for 1,000 rows of a million), which ICU orders as SQLite does
  around `/` and `0`, plus a recheck of the rows in the range: `LIKE 'key/%'` under `"C"` when paths are case-sensitive (ICU puts `A/x` inside
  `['a/', 'a0')`), `ILIKE` under `und-x-icu` when not (ignorable characters put `a`+U+200B`/b` inside it).

## Columns and values

- **Computed columns stored** (`stored: true`, SQL `CAST("Width" AS bigint) * "Height"`): virtual ones exist only
  from 18, and even there can't be indexed. Tables are new, so storing costs no rewrite.
- **Dates**: every `DateTime` in `timestamp without time zone`, written with `Kind` set to `Unspecified` (a
  convention in `ConfigureConventions`, PostgreSQL only). The app writes UTC (most columns) and local times (file
  dates); Npgsql refuses `Kind=Utc` in `timestamp` and `Kind=Local` in `timestamptz`. Values read back `Unspecified`,
  as SQL Server and SQLite already give. Not Npgsql's legacy switch (process-wide, deprecated).
- **`Contains` on a list** becomes `= ANY(@array)`, one parameter: 50,000 ids passed. The batches written for SQL
  Server's 2,100 parameters stay (harmless).
- **Retries**: `EnableRetryOnFailure()`, as SQL Server: explicit transactions already run inside
  `CreateExecutionStrategy()`.

## Other branches to teach (8.3b)

- `DatabaseSchema`: `Migrate` (as SQL Server). `InstalledVersion.HasTableAsync`: `information_schema.tables` in
  schema `sfe`. `OldFingerprints`: nothing (no v1 hash on PostgreSQL).
- `isSqlServer` in the models becomes the provider: schema, collations, computed SQL, `NameKey`.
- `IsSqlite()` in `RemoteIndexSearch`, `RemoteScopeTagger`, `RemoteTrees`: "uses ranges" (SQLite and PostgreSQL).
- `BackupSources`, `ServerFiles`, `TenantHost`, the two `ServiceCollectionExtensions`: PostgreSQL as SQL Server
  (no file of SFE's own: the backup holds the configuration, the data is the server's: `pg_dump`).

## Gotchas met

- A 1,000,000-row `UPDATE` killed a PostgreSQL limited to 512 MB (the tool gives it 1 GB).
- `dotnet run --file` defaults to NativeAOT, where EF can't build a model: `#:property PublishAot=false`.
- Npgsql quotes a collation name whole: `UseCollation("\"sfe\".x")` looks for a collation named `"sfe".x`.

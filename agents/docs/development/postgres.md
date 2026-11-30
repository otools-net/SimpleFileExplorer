# PostgreSQL: the third provider

Code: `SfeDatabase` (`UseNpgsql`, `PreparePostgres`), `ModelDialect` (what the model writes per provider),
`PostgresCollations`, `PostgresDates`, `PostgresLike`, `DatabaseSchema`, `InstalledVersion`,
`SearchPredicateBuilder.InTree`, `RemoteSearchScope`, `TenantHost`, `BackupWriter`; migrations in
`src/Sfe.Core.Postgres`. Tests: `PostgresMigrationTests`, and the whole suite on PostgreSQL
([testing-backend](testing-backend.md#postgresql)). Measurements and the test server:
[postgres-check](../../tools/postgres-check/README.md). The other providers: [database](database.md).

Decided on 2026-11-30 from measurements on PostgreSQL 15.20, 17.12 and 18.7 (`postgres:*-alpine` in Docker) with
Npgsql's EF provider 10.0.4. "Default taken" marks a choice the owner may change.

## Package and versions

- `Npgsql.EntityFrameworkCore.PostgreSQL` **10.0.3**, in `Sfe.Core` next to the two others: 10.0.4 (the one
  measured) needs EF Core 10.0.15, the rest of the app is on 10.0.12; move them together.
- **Lowest PostgreSQL: 15** (default taken): 14 left support on 2026-11-12; everything below works the same on 15, 17
  and 18. PostgreSQL must have ICU (the official images and every build from 16 on do).
- The account needs `CREATE` on the database (SFE makes its schema and collations); owning it is simplest.

## Configuration and schema

- `Sfe:Database:Provider` = `Postgres`, `ConnectionStrings` as today (`Host=…;Database=…;Username=…;Password=…`).
- **Schema `sfe`, lowercase** (SQL Server's is `SFE`): the collations live in it and are named without a schema, so
  the connection's search path must start with it, and an unquoted `Search Path=SFE` is folded to `sfe`. SFE adds
  `Search Path=sfe` to the connection string when it has none (`NpgsqlConnectionStringBuilder`). Not `public`: from
  15 on only the database's owner may create objects there.
- Table and column names stay as the model has them (`"Files"`, `"FullName"`): quoted, as on SQLite. Raw SQL in the
  model (check constraints) quotes them through `ModelDialect.Column`: PostgreSQL folds unquoted names.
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
- **`C`** for `NameKey` (bytes, as `Latin1_General_BIN2`) and for the connections' keys (`RemoteFiles.FullName`,
  `RemoteDirectories.FullName`: normalised already, compared by bytes as SQLite does, so their ranges work as is).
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

- **`EF.Functions.Like` is rewritten** to `ILike(Collate(column, "und-x-icu"), …)` before each query is compiled
  (`PostgresLike`, an `IQueryExpressionInterceptor` added by `SfeDatabase`): SFE's `LIKE` ignores case on every
  provider, callers write it once. A new `LIKE` needs nothing more.
- `LIKE` on a nondeterministic column **fails before 18** ("nondeterministic collations are not supported for LIKE",
  `ILIKE` too); on 18 it works but scans: 1.6 s per million names. EF turns `StartsWith`, `EndsWith` and
  `Contains(string)` into `LIKE`: **never on an `sfe_nocase` / `sfe_path` column** (today: `RemoteTrees`; 8.3c's
  suite finds any other).
- **Searches** (`SearchPredicateBuilder`, `RemoteSearchScope`): `EF.Functions.ILike(EF.Functions.Collate(column,
  "und-x-icu"), pattern, "\\")`: 0.57–0.64 s per million names (no index helps `%term%`, as on the others).
  `COLLATE "default"` took 0.25–0.32 s but folds case by the database's locale (a `C` database: ASCII only), so not
  it. `EscapeLike` works as is (its `[` escape is harmless). Faster later: a `pg_trgm` index (an open point).
- The audit log's `LIKE` (plain columns: case-sensitive on PostgreSQL) becomes `ILIKE` the same way.
- **Below a folder, connections** (`RemoteTrees`, `RemoteSearchScope`): SQLite's range (`>= 'key/' AND < 'key0'`),
  their keys being in `C`.
- **Below a folder, the library** (`SearchPredicateBuilder.InTree`, which takes the context for it: `PathFilter`,
  `WhereVisible` too): the folder itself by `=`, or the range `>= 'prefix' AND < 'prefix' + U+FFFF` on the path index
  (4–8 ms for 1,000 rows of a million), then the rows in it rechecked by the `ILIKE` and the start compared under the
  column's collation, as the other providers do. U+FFFF, not `'key0'`: ICU sorts punctuation by its own table, where
  `\` (Windows paths) comes after `]`, and U+FFFF after every character. The recheck drops what ICU's order puts in
  the range: another case on a case-sensitive system (`A/x` for `a/`), ignorable characters (`a`+U+200B`/b`).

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

## Other branches

- `DatabaseSchema`: `Migrate` (as SQL Server). `InstalledVersion.HasTableAsync`: `information_schema.tables` in
  schema `sfe`. `OldFingerprints`: nothing (no v1 hash on PostgreSQL).
- The models take a `ModelDialect` (`Of(Database)`): schema, collations, computed SQL, `NameKey`, quoted names.
  SQL Server's and SQLite's models are unchanged by it (`has-pending-model-changes` says so for SQL Server).
- `RemoteIndexSearch`, `RemoteScopeTagger`: ranges on every provider but SQL Server.
- `TenantHost`: a space's database is `<database>_<slug>` (`sfe_<slug>` without one), as on SQL Server.
- `BackupWriter`: no file of SFE's own; the zip names each database and its README says `pg_dump`.
  `BackupSources`, `ServerFiles`, the two `ServiceCollectionExtensions`: PostgreSQL as SQL Server.

## Gotchas met

- **Microseconds**: `timestamp` keeps 6 digits, .NET 7 (SQL Server's `datetime2` too). Code comparing a stored date
  with a fresh one must allow for it (scans already allow a second: `SameTimestamp`; search cursors come from stored
  values).
- **`StartsWith`, `EndsWith`, `Contains(string)`** on a library column (`sfe_nocase`, `sfe_path`) pass on 18 and
  fail on 15 and 17 ("nondeterministic collations are not supported for LIKE"): SFE's code and tests use
  `EF.Functions.Like` (`TestLibrary.LikePrefix` in tests) or a range. The suite on 15 finds them; 18 doesn't.
- Npgsql EF 10.0.4 requires EF Core 10.0.15 (NU1605 downgrade error with the app's 10.0.12): 10.0.3 is used.

- A 1,000,000-row `UPDATE` killed a PostgreSQL limited to 512 MB (the tool gives it 1 GB).
- `dotnet run --file` defaults to NativeAOT, where EF can't build a model: `#:property PublishAot=false`.
- Npgsql quotes a collation name whole: `UseCollation("\"sfe\".x")` looks for a collation named `"sfe".x`.

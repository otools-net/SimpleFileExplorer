# Database: three providers

SQL Server, SQLite and PostgreSQL ([postgres](postgres.md) has what is particular to it). What the model writes
differently per provider (schema, collations, computed columns, quoted names in raw SQL) goes through `ModelDialect`.

Code: `src/Sfe.Core/Data/` (`SfeDbContext`, `Migrations/`, `DatabaseInitializer`, `SfeDatabase`, `AccessDbContext`,
`AccessMigrations/`, `AccessDatabaseInitializer`), entities in `Data/Entities/`. Migration commands:
[commands.md](../environment/commands.md). Upgrade rules: [production-upgrades.md](production-upgrades.md).

- **Every provider must work.** A model change adds a migration for SQL Server (`Data/Migrations`, schema `SFE`)
  **and one of the same name for PostgreSQL** (`src/Sfe.Core.Postgres/Migrations`, schema `sfe`; commands in
  [commands](../environment/commands.md)), and keeps SQLite's rule below. Migrations are shipped: only add new ones.
- PostgreSQL's migrations are tested by `PostgresMigrationTests` (inconclusive without `SFE_TEST_POSTGRES`), and the
  whole suite runs on PostgreSQL too ([testing-backend](testing-backend.md#postgresql)).
- SQL Server migrations are tested on a real server by `SqlServerMigrationTests` (inconclusive without
  `SFE_TEST_SQLSERVER`, a connection string without a database; CI has a service container; LocalDB here): every
  migration of both contexts applies to an empty database with no model change left out, and **a data migration gets
  a test there** (migrate to the one before, seed rows in SQL, as the model of that time had them, migrate on, read
  them back; `FingerprintsV2` is the example).
- SQLite has no migrations: `DatabaseInitializer.AddMissingSqliteObjectsAsync` must create new tables **and indexes**
  in existing files (it also sets WAL) and adds new **nullable** columns (`ALTER TABLE ADD COLUMN`, from the model;
  computed ones last, as `GENERATED ALWAYS AS (…) VIRTUAL`; `pragma_table_xinfo`, since `table_info` hides generated
  columns). Other column changes to existing tables are not handled on SQLite: make new columns nullable.
- Indexed strings need a max length on SQL Server; SQL Server caps paths at 260 (`SfeDbContext.MaxPathLength`).
- Schema: tables in schema `SFE` on SQL Server (`Directories`, `Files`, tags in `TagDefinitions`). Entities: one class
  per file in `Index/ Tags/ MissingFiles/ Tasks/ Access/`, all in namespace `Otools.Net.Sfe.Core.Data`.
- `dotnet ef migrations add` writes CRLF (with BOM): normalise the new files and the snapshot to LF
  ([line-endings.md](../environment/line-endings.md)).
- The match count query is unordered on purpose and EF's `RowLimitingOperationWithoutOrderByWarning` is ignored: order
  every `Take` ([search-sort.md](../features/search-sort.md)).
- SQL Server uses `EnableRetryOnFailure`: an explicit transaction must run inside
  `db.Database.CreateExecutionStrategy().ExecuteAsync(...)` (as `SettingRows`, `DeleteGroupAsync`), or it throws.
- SQL Server refuses two cascade paths to one table (e.g. `Tenants→Groups→FolderRules` and `Tenants→FolderRules`):
  make one `ClientCascade` and delete those rows in the service.
- SQLite connection pool gotchas: [testing-backend.md](testing-backend.md).

## Changing the access database

- `dotnet ef migrations add <Name> --context AccessDbContext --project src/Sfe.Core --output-dir Data/AccessMigrations`,
  then LF line endings but **keep the BOM** (the shipped migrations have one); SQLite adds the table and the nullable
  column by itself (`DatabaseSchema`), tested by dropping them (`ALTER TABLE … DROP COLUMN` works on the bundled
  SQLite).

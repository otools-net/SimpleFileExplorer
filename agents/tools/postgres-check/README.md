# PostgreSQL check

What PostgreSQL and Npgsql do with the SQL and model habits SFE needs, on real servers in Docker: the measurements
behind [postgres](../../docs/development/postgres.md).

```sh
bash agents/tools/postgres-check/run.sh                    # Git Bash; Docker Desktop started first; 15 17 18
bash agents/tools/postgres-check/run.sh --dotnet 15 18     # also probe.cs (Npgsql's EF provider)
bash agents/tools/postgres-check/run.sh --dotnet --no-sql 18
bash agents/tools/postgres-check/run.sh --keep 18          # leaves sfe-postgres-check-18 up (then docker rm -f)
```

- One `postgres:<version>-alpine` container per version (about 430 MB each, pulled once), 1 GB of memory at most,
  on a port Docker picks; removed after unless `--keep`. A version runs in about a minute.
- `probe.sql` (through `psql` in the container): the ICU case-insensitive collation (unique, `=`, ranges, `LIKE` /
  `ILIKE`), generated columns, a million rows with timings and plans, `citext` for comparison. Errors are part of the
  output (`ON_ERROR_STOP` off): an `ERROR` line may be the answer (e.g. `LIKE` refused before 18).
- `probe.cs` (`dotnet run --file`, .NET 10; restores the package once): `DateTime` kinds, EF's SQL for `Contains`,
  `StartsWith`, `ILike` + `Collate`, the schema and collation search path.
- Afterwards: `docker desktop stop`, `wsl --shutdown`; images: `docker image rm postgres:15-alpine …`.

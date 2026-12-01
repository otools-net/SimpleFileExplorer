#:package Npgsql.EntityFrameworkCore.PostgreSQL@10.0.4
#:property PublishAot=false
// What Npgsql and its EF provider do with SFE's model habits (agents/docs/development/postgres.md).
// Run by run.sh --dotnet, with SFE_CHECK_POSTGRES set to a connection string without a database.
using Microsoft.EntityFrameworkCore;
using Npgsql;

var server = Environment.GetEnvironmentVariable("SFE_CHECK_POSTGRES")
    ?? throw new InvalidOperationException("SFE_CHECK_POSTGRES is not set");

// The collations live in schema sfe (since 15, only the database owner may create in public): found by the search path
// (lowercase: an unquoted name in it is folded).
var connection = server + ";Database=sfe_probe;Search Path=sfe";

await using (var db = new ProbeDb(connection))
{
    await db.Database.EnsureDeletedAsync();
    Console.WriteLine("== EnsureCreated (collation, stored computed column, schema sfe)");
    await db.Database.EnsureCreatedAsync();

    Console.WriteLine("== DateTime kinds into timestamp without time zone");
    foreach (var kind in new[] { DateTimeKind.Local, DateTimeKind.Unspecified, DateTimeKind.Utc })
        await Try(
            $"write Kind={kind}",
            async () =>
            {
                db.Rows.Add(
                    new Row
                    {
                        Name = $"k-{kind}",
                        Written = DateTime.SpecifyKind(new DateTime(2026, 11, 30, 12, 0, 0), kind),
                    }
                );
                await db.SaveChangesAsync();
            },
            () => db.ChangeTracker.Clear()
        );
    var read = await db.Rows.AsNoTracking().FirstAsync();
    Console.WriteLine($"   read back: Kind={read.Written.Kind}");
    await Try("query with a Local parameter", async () =>
    {
        var local = DateTime.Now;
        await db.Rows.CountAsync(r => r.Written < local);
    });
    await Try("query with a Utc parameter", async () =>
    {
        var utc = DateTime.UtcNow;
        await db.Rows.CountAsync(r => r.Written < utc);
    });

    Console.WriteLine("== Translations");
    var ids = Enumerable.Range(1, 50_000).ToList();
    var names = new List<string> { "a", "b" };
    var prefix = "Folder/";
    Show(db.Rows.Where(r => ids.Contains(r.Id)));
    Show(db.Rows.Where(r => names.Contains(r.Name)));
    Show(db.Rows.Where(r => r.Name.StartsWith(prefix)));
    Show(db.Rows.Where(r => EF.Functions.ILike(EF.Functions.Collate(r.Name, "und-x-icu"), "%x\\_%", "\\")));
    Show(db.Rows.Where(r => string.Compare(r.Name, prefix) >= 0));
    Show(db.Rows.OrderBy(r => r.Key).Take(10));
    await Try("50,000 ids in Contains", () => db.Rows.CountAsync(r => ids.Contains(r.Id)));
    await Try("ILIKE on the nondeterministic column through Collate", () =>
        db.Rows.CountAsync(r => EF.Functions.ILike(EF.Functions.Collate(r.Name, "und-x-icu"), "%K-%"))
    );
    await Try("EF.Functions.Like on the nondeterministic column", () =>
        db.Rows.CountAsync(r => EF.Functions.Like(r.Name, "%k-%"))
    );
    Console.WriteLine($"   equality ignoring case: {await db.Rows.CountAsync(r => r.Name == "K-LOCAL")}");
}

await using (var db = new ProbeDb(connection))
    await db.Database.EnsureDeletedAsync();

static void Show(IQueryable query)
{
    var sql = query.ToQueryString().Split('\n').Where(l => !l.StartsWith("--")).Select(l => l.Trim());
    var text = string.Join(" ", sql);
    Console.WriteLine("   " + (text.Length > 230 ? text[..230] + "…" : text));
}

static async Task Try(string what, Func<Task> action, Action? after = null)
{
    try
    {
        await action();
        Console.WriteLine($"   {what}: ok");
    }
    catch (Exception e)
    {
        var inner = e.InnerException ?? e;
        Console.WriteLine($"   {what}: {inner.GetType().Name}: {inner.Message.Split('\n')[0]}");
    }
    after?.Invoke();
}

class Row
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string? Key { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public long Pixels { get; set; }
    public DateTime Written { get; set; }
}

class ProbeDb(string connection) : DbContext
{
    public DbSet<Row> Rows => Set<Row>();

    protected override void OnConfiguring(DbContextOptionsBuilder options) =>
        options.UseNpgsql(connection, o => o.EnableRetryOnFailure());

    // Every DateTime kept as written (wall clock), as SQL Server's datetime2 and SQLite's text do: Npgsql refuses
    // Kind=Utc in timestamp without time zone (and Kind=Local in timestamptz); the app writes both kinds.
    protected override void ConfigureConventions(ModelConfigurationBuilder conventions)
    {
        conventions.Properties<DateTime>().HaveConversion<AsWritten>().HaveColumnType("timestamp without time zone");
        conventions.Properties<DateTime?>().HaveConversion<AsWritten>().HaveColumnType("timestamp without time zone");
    }

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.HasDefaultSchema("sfe");
        model.HasCollation("sfe", "sfe_nocase", locale: "und-u-ks-level2", provider: "icu", deterministic: false);
        model.Entity<Row>(e =>
        {
            e.ToTable("Rows");
            e.Property(r => r.Name).HasMaxLength(260).UseCollation("sfe_nocase");
            e.HasIndex(r => r.Name).IsUnique();
            e.Property(r => r.Key).HasMaxLength(400).UseCollation("C");
            e.Property(r => r.Pixels).HasComputedColumnSql("CAST(\"Width\" AS bigint) * \"Height\"", stored: true);
        });
    }
}

class AsWritten()
    : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTime, DateTime>(
        v => DateTime.SpecifyKind(v, DateTimeKind.Unspecified),
        v => v
    );

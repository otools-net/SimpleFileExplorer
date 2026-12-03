using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Options.Server;

namespace Otools.Net.Sfe.Core.Postgres;

/// <summary>
/// Used by <c>dotnet ef migrations add &lt;Name&gt; --project src/Sfe.Core.Postgres --context SfeDbContext
/// --output-dir Migrations</c> (no server needed to add a migration).
/// </summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<SfeDbContext>
{
    public const string ConnectionString = "Host=localhost;Database=sfe-design;Username=postgres";

    public SfeDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<SfeDbContext>();
        SfeDatabase.Configure(options, DatabaseProvider.Postgres, ConnectionString);
        return new SfeDbContext(options.Options);
    }
}

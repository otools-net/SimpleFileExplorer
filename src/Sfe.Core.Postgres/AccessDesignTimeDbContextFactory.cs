using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Options.Server;

namespace Otools.Net.Sfe.Core.Postgres;

/// <summary>
/// Used by <c>dotnet ef migrations add &lt;Name&gt; --project src/Sfe.Core.Postgres --context AccessDbContext
/// --output-dir AccessMigrations</c>.
/// </summary>
internal sealed class AccessDesignTimeDbContextFactory : IDesignTimeDbContextFactory<AccessDbContext>
{
    public AccessDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<AccessDbContext>();
        SfeDatabase.Configure(
            options,
            DatabaseProvider.Postgres,
            DesignTimeDbContextFactory.ConnectionString,
            AccessDbContext.MigrationsHistoryTable
        );
        return new AccessDbContext(options.Options);
    }
}

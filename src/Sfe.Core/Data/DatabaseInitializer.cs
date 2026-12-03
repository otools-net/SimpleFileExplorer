using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Otools.Net.Sfe.Core.Data;

/// <summary>Creates or updates a library's index database.</summary>
public sealed class DatabaseInitializer(IDbContextFactory<SfeDbContext> dbFactory, ILogger<DatabaseInitializer> logger)
{
    /// <summary>Applies the migrations not applied yet; on SQLite, adds the tables missing.</summary>
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await DatabaseSchema.InitializeAsync(db, logger, cancellationToken);
        await OldFingerprints.ClearAsync(db, logger, cancellationToken);
    }
}

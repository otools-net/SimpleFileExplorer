using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Indexing;

namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// Fingerprints of indexed files made before 2.0 (<see cref="FileFingerprint"/> version 1) are cleared, so that scans
/// make them again and duplicates never compare two versions. SQL Server does it once, in the migration
/// <c>FingerprintsV2</c>; SQLite has no migrations, so it is done at each start, on the <c>Sha1</c> index: values
/// before <c>2:</c> or from <c>2;</c> on (SQLite compares bytes), nothing to read once done.
/// </summary>
internal static class OldFingerprints
{
    public static async Task ClearAsync(SfeDbContext db, ILogger logger, CancellationToken cancellationToken)
    {
        if (!db.Database.IsSqlite())
            return;

        var cleared = await db.Database.ExecuteSqlRawAsync(
            """UPDATE "Files" SET "Sha1" = NULL WHERE "Sha1" < '2:' OR "Sha1" >= '2;'""",
            cancellationToken
        );
        if (cleared > 0)
        {
            logger.LogWarning("Cleared {Count} file fingerprints made before 2.0: scans make them again", cleared);
        }
    }
}

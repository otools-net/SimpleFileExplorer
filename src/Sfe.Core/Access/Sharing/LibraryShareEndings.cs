using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Access.Sharing;

/// <summary>
/// The public shares of this library's space ended when their targets go: deleted or moved to the trash through SFE
/// (<see cref="PublicShareEndReason.Deleted"/>), or folders that a scan finds gone
/// (<see cref="PublicShareEndReason.Missing"/>), and the links to a collection deleted. Best effort: the disk has
/// changed already, and a share whose target is gone is refused by the anonymous routes anyway.
/// </summary>
public sealed class LibraryShareEndings(
    TenantBinding tenant,
    PublicShareTargets targets,
    ILogger<LibraryShareEndings> logger
)
{
    /// <summary>
    /// Ends the shares at or below each of <paramref name="gone"/> (root-relative paths); a failure is logged.
    /// </summary>
    public async Task EndAsync(IEnumerable<string> gone, PublicShareEndReason reason)
    {
        if (tenant.TenantId is not { } tenantId)
            return;
        foreach (var path in gone)
            await TryEndAsync(tenantId, path, reason);
    }

    /// <summary>
    /// Ends the links to the collection <paramref name="collectionId"/>, deleted (agents/docs/features/collections.md);
    /// a failure is logged (a request finding the collection gone ends them anyway).
    /// </summary>
    public async Task EndCollectionAsync(int collectionId)
    {
        if (tenant.TenantId is not { } tenantId)
            return;
        try
        {
            var ended = await targets.EndCollectionAsync(
                tenantId,
                collectionId,
                PublicShareEndReason.Deleted,
                CancellationToken.None
            );
            if (ended > 0)
            {
                logger.LogInformation(
                    "Public shares: {Count} ended, collection #{Id} was deleted",
                    ended,
                    collectionId
                );
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "The public links of collection #{Id} could not be ended", collectionId);
        }
    }

    /// <summary>The shares at or below one path ended; logged when some were, or when it failed.</summary>
    private async Task TryEndAsync(int tenantId, string path, PublicShareEndReason reason)
    {
        try
        {
            // Not the request's token: the person leaving must not leave a share working on a deleted target.
            var ended = await targets.EndAtOrBelowAsync(tenantId, path, reason, CancellationToken.None);
            if (ended > 0)
                logger.LogInformation("Public shares: {Count} ended, {Path} is gone ({Reason})", ended, path, reason);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "The public shares of {Path} could not be ended", path);
        }
    }
}

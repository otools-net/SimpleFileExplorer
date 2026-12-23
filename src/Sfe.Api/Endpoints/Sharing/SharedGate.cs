using Otools.Net.Sfe.Api.Security.ProtectedSecrets;
using Otools.Net.Sfe.Core.Access.Sharing;
using Otools.Net.Sfe.Core.Collections;
using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Api.Endpoints.Sharing;

/// <summary>
/// Whether a public share answers its guests now (agents/docs/features/public-shares.md, §3), asked at every request:
/// the request's pass of the share at its current stamp; the share neither ended nor expired; its space and owner as
/// <see cref="SharedSpaces"/> checks them; its file or folder still there, which its owner may still view and share,
/// folder rules as they are now, or its collection still there and its owner's. A target found gone ends the share.
/// Every refusal is the same: no scope.
/// </summary>
public sealed class SharedGate(
    PublicShareGuests guests,
    SharePasses passes,
    SharedSpaces spaces,
    PublicShareTargets targets,
    TimeProvider clock,
    ILogger<SharedGate> logger
)
{
    /// <summary>
    /// The share of id <paramref name="id"/> when the request carries its pass, the share answers now and it is used
    /// as <paramref name="use"/> says: a drop link is never read, only sent files (agents/docs/features/file-drop.md).
    /// </summary>
    internal async Task<SharedScope?> PassedAsync(HttpContext context, long id, SharedUse use = SharedUse.Read)
    {
        if (passes.StampOf(context, id) is not { } stamp)
            return null;
        var share = await guests.FindAsync(id, context.RequestAborted);
        if (share is null || share.PassStamp != stamp || !Fits(share, use))
            return null;
        return await ScopeAsync(share, context.RequestAborted);
    }

    /// <summary>A drop link answers only its summary and its uploads; other links never take files.</summary>
    private static bool Fits(GuestShare share, SharedUse use) =>
        use switch
        {
            SharedUse.Read => !share.IsDrop,
            SharedUse.Drop => share.IsDrop,
            _ => true,
        };

    /// <summary>What <paramref name="share"/> gives now; null when it doesn't answer its guests.</summary>
    internal async Task<SharedScope?> ScopeAsync(GuestShare share, CancellationToken cancellationToken)
    {
        if (!share.IsOpenAt(clock.GetUtcNow().UtcDateTime))
            return null;
        if (await spaces.ScopeAsync(share, cancellationToken) is not { } scope)
            return null;
        if (share.IsCollection)
            return await CollectionAnswersAsync(scope, cancellationToken) ? scope : null;
        if (share.Kind != PublicShareKind.Items && !await TargetAnswersAsync(scope, cancellationToken))
            return null;
        // A drop link stops as soon as its owner may no longer upload into its folder.
        return !share.IsDrop || scope.MayReceive() ? scope : null;
    }

    /// <summary>
    /// The link's collection is there and still belongs to the link's owner (kept in the scope for this request); a
    /// collection gone ends the link, so that a collection made later with its id never takes it over.
    /// </summary>
    private async Task<bool> CollectionAnswersAsync(SharedScope scope, CancellationToken cancellationToken)
    {
        var share = scope.Share;
        if (share.CollectionId is not { } id)
            return false;
        var collection = await scope.Library.GetRequiredService<CollectionStore>().GetAsync(id, cancellationToken);
        if (collection is not null && collection.OwnerId == share.UserId)
        {
            scope.Collection = collection;
            return true;
        }
        var ended = await targets.EndCollectionAsync(
            share.TenantId,
            id,
            PublicShareEndReason.Missing,
            cancellationToken
        );
        if (ended > 0)
        {
            logger.LogInformation(
                "Public shares: share #{Id} ended, its collection #{Collection} is gone",
                share.Id,
                id
            );
        }

        return false;
    }

    /// <summary>
    /// The share's file or folder is there and its owner may share it; a target gone ends the share, so that a file
    /// made later under the same name is never given by it.
    /// </summary>
    private async Task<bool> TargetAnswersAsync(SharedScope scope, CancellationToken cancellationToken)
    {
        if (scope.Target(out var gone) is not null)
            return true;
        if (gone && await targets.EndMissingAsync(scope.Share.Id, cancellationToken))
        {
            logger.LogInformation(
                "Public shares: share #{Id} ended, its target {Path} is gone",
                scope.Share.Id,
                scope.Share.Path
            );
        }
        return false;
    }
}

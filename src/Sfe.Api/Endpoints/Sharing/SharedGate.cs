using Otools.Net.Sfe.Api.Security.ProtectedSecrets;
using Otools.Net.Sfe.Core.Access.Sharing;
using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Api.Endpoints.Sharing;

/// <summary>
/// Whether a public share answers its guests now (agents/docs/features/public-shares.md, §3), asked at every request:
/// the request's pass of the share at its current stamp; the share neither ended nor expired; its space and owner as
/// <see cref="SharedSpaces"/> checks them; its file or folder still there, which its owner may still view and share,
/// folder rules as they are now. A target found gone ends the share. Every refusal is the same: no scope.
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
    /// <summary>The share of id <paramref name="id"/> when the request carries its pass and the share answers now.</summary>
    internal async Task<SharedScope?> PassedAsync(HttpContext context, long id)
    {
        if (passes.StampOf(context, id) is not { } stamp)
            return null;
        var share = await guests.FindAsync(id, context.RequestAborted);
        return share is not null && share.PassStamp == stamp ? await ScopeAsync(share, context.RequestAborted) : null;
    }

    /// <summary>What <paramref name="share"/> gives now; null when it doesn't answer its guests.</summary>
    internal async Task<SharedScope?> ScopeAsync(GuestShare share, CancellationToken cancellationToken)
    {
        if (!share.IsOpenAt(clock.GetUtcNow().UtcDateTime))
            return null;
        if (await spaces.ScopeAsync(share, cancellationToken) is not { } scope)
            return null;
        return share.Kind == PublicShareKind.Items || await TargetAnswersAsync(scope, cancellationToken) ? scope : null;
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

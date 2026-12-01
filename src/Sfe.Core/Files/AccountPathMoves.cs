using Otools.Net.Sfe.Core.Access;

namespace Otools.Net.Sfe.Core.Files;

/// <summary>
/// What accounts keep by path in this library, in the accounts' database, following a move: quick links, home
/// folders, recent files.
/// </summary>
public sealed class AccountPathMoves(
    TenantBinding tenant,
    QuickLinkService? quickLinks = null,
    HomeFolderService? homeFolders = null,
    RecentFileService? recentFiles = null
)
{
    internal async Task MoveQuickLinksAsync(PathMove move, CancellationToken cancellationToken)
    {
        if (quickLinks is not null && tenant.TenantId is { } tenantId)
            await quickLinks.MovePathsAsync(tenantId, move.FromRelative, move.ToRelative, cancellationToken);
    }

    /// <summary>The home folders at or below a moved folder (a file is no one's home).</summary>
    internal async Task MoveHomeFoldersAsync(PathMove move, CancellationToken cancellationToken)
    {
        if (move.IsFolder && homeFolders is not null && tenant.TenantId is { } tenantId)
            await homeFolders.MovePathsAsync(tenantId, move.FromRelative, move.ToRelative, cancellationToken);
    }

    internal async Task MoveRecentFilesAsync(PathMove move, CancellationToken cancellationToken)
    {
        if (recentFiles is not null && tenant.TenantId is { } tenantId)
            await recentFiles.MovePathsAsync(tenantId, move.FromRelative, move.ToRelative, cancellationToken);
    }
}

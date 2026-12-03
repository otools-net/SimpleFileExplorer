using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.PersonalPlaces;

namespace Otools.Net.Sfe.Core.Files.MovedPaths;

/// <summary>
/// What accounts keep by path in this library, in the accounts' database, following a move: quick links, home
/// folders, folder orders, recent files.
/// </summary>
public sealed class AccountPathMoves(
    TenantBinding tenant,
    QuickLinkService quickLinks,
    HomeFolderService homeFolders,
    FolderOrderService folderOrders,
    RecentFileService recentFiles
)
{
    internal async Task MoveQuickLinksAsync(PathMove move, CancellationToken cancellationToken)
    {
        if (tenant.TenantId is { } tenantId)
            await quickLinks.MovePathsAsync(tenantId, move.FromRelative, move.ToRelative, cancellationToken);
    }

    /// <summary>The home folders at or below a moved folder (a file is no one's home).</summary>
    internal async Task MoveHomeFoldersAsync(PathMove move, CancellationToken cancellationToken)
    {
        if (move.IsFolder && tenant.TenantId is { } tenantId)
            await homeFolders.MovePathsAsync(tenantId, move.FromRelative, move.ToRelative, cancellationToken);
    }

    /// <summary>The orders kept for a moved folder and the folders below it.</summary>
    internal async Task MoveFolderOrdersAsync(PathMove move, CancellationToken cancellationToken)
    {
        if (move.IsFolder && tenant.TenantId is { } tenantId)
            await folderOrders.MovePathsAsync(tenantId, move.FromRelative, move.ToRelative, cancellationToken);
    }

    internal async Task MoveRecentFilesAsync(PathMove move, CancellationToken cancellationToken)
    {
        if (tenant.TenantId is { } tenantId)
            await recentFiles.MovePathsAsync(tenantId, move.FromRelative, move.ToRelative, cancellationToken);
    }
}

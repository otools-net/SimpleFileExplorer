using Otools.Net.Sfe.Api.Security.JobChecks;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Access.Sharing;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Files.ZipArchives;

namespace Otools.Net.Sfe.Api.Endpoints.Sharing;

/// <summary>
/// What a zip of a public share may hold (agents/docs/features/public-shares.md, §4): what its owner may view and
/// download now (<see cref="ArchiveAccess"/> over the owner), narrowed to the share: at or below its file, folder or
/// items, its sub-folders only when the share shows them. The note of what was left out names paths from the share,
/// never the folders above it.
/// </summary>
internal sealed class SharedArchiveAccess(SharedScope scope) : IArchiveAccess
{
    private readonly ArchiveAccess _owner = new(scope.Owner, scope.Paths, scope.ServerFiles, scope.Work);

    /// <inheritdoc/>
    public ArchiveVerdict Check(string path)
    {
        if (BaseOf(path) is not { } target)
            return ArchiveVerdict.Hidden;
        // Without sub-folders: a folder below the target is left out (the walk asks only of folders, and of items).
        if (!scope.Share.ShowSubfolders && FolderPolicy.IsBelow(path, target.Path) && Directory.Exists(Full(path)))
            return ArchiveVerdict.Hidden;
        return _owner.Check(path);
    }

    /// <inheritdoc/>
    public bool IsProtected(string fullPath) => _owner.IsProtected(fullPath);

    /// <inheritdoc/>
    public bool IsProtectedReal(string realPath) => _owner.IsProtectedReal(realPath);

    /// <inheritdoc/>
    public string Shown(string path)
    {
        if (BaseOf(path) is not { } target)
            return Path.GetFileName(path.TrimEnd('/'));
        var name = target.Path[(target.Path.LastIndexOf('/') + 1)..];
        return name + path[target.Path.Length..];
    }

    /// <summary>The share's file, folder or item that <paramref name="path"/> is at or below; null for none.</summary>
    private GuestShareItem? BaseOf(string path)
    {
        var share = scope.Share;
        var targets =
            share.Kind == PublicShareKind.Items ? share.Items
            : share.Path is { } target ? [new GuestShareItem(0, target)]
            : [];
        return targets.FirstOrDefault(t => t.Path.Length > 0 && FolderPolicy.IsSameOrBelow(path.TrimEnd('/'), t.Path));
    }

    private string Full(string path) => scope.Paths.TryResolve(path, out var full) ? full : string.Empty;
}

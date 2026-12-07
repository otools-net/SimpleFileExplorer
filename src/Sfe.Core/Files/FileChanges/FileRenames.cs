using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Files.DiskAccess;
using Otools.Net.Sfe.Core.Files.MovedPaths;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Files.FileChanges;

/// <summary>
/// Renames in place (agents/docs/features/new-folder-and-rename.md): the new name checked, the folder rules made ready
/// to follow, the disk, then what SFE keeps by path (<see cref="PathMoves"/>). The routes have checked the rights and
/// folder rules of the person (<see cref="FolderPolicy.AllowsThroughout"/> for a folder renamed).
/// </summary>
public sealed class FileRenames(
    LibraryPaths paths,
    LibraryBrowser browser,
    ScanCoordinator scans,
    PathMoves moves,
    NewNameChecks names,
    TenantBinding tenant,
    FolderRuleService rules,
    ILogger<FileOperations> logger
)
{
    /// <summary>
    /// Renames the file or folder <paramref name="path"/> to <paramref name="name"/>, in the same folder: what SFE
    /// keeps by path (index rows and tags, folder rules, settings, quick links, caches) follows it.
    /// </summary>
    public async Task<FileOperationResult> RenameAsync(
        string? path,
        string? name,
        FileActor actor,
        CancellationToken cancellationToken = default
    )
    {
        if (!ExistingItem.TryFind(paths, path, out var existing))
            return FileOperationResult.Fail(FileOperationStatus.NotFound, "The file or folder was not found.");

        var parentPath = ParentOf(existing.Canonical);
        if (names.Check(parentPath, name) is { Error: { } error })
            return error;
        var rename = new Rename(
            existing,
            Path.Join(Path.GetDirectoryName(existing.Full)!, name),
            parentPath.Length == 0 ? name! : $"{parentPath}/{name}",
            name!
        );
        if (string.Equals(Path.GetFileName(existing.Full), name, StringComparison.Ordinal))
            return new FileOperationResult(FileOperationStatus.Done, Item(existing.Full, existing.IsFolder));

        if (!rename.CaseOnly && (File.Exists(rename.Target) || Directory.Exists(rename.Target)))
            return FileOperations.Exists(name!);
        var growth = rename.Target.Length - existing.Full.Length;
        if (await names.TooLongForTheIndexAsync(existing.Full, growth, cancellationToken) is { } tooLong)
            return FileOperationResult.Fail(FileOperationStatus.Invalid, tooLong);

        using var operation = scans.TryBeginOperation(existing.Full, rename.Target);
        if (operation is null)
            return FileOperations.ScanRunning();
        var (ruleMove, refused) = await BeginRuleMoveAsync(rename, actor, cancellationToken);
        if (refused is not null)
            return refused;
        await using (ruleMove)
        {
            if (await RenameOnDiskAsync(rename, ruleMove, actor, cancellationToken) is { } failed)
                return failed;
        }

        logger.LogInformation("{Account} renamed {Path} to {Name}", actor.Name, existing.Canonical, name);
        return new FileOperationResult(FileOperationStatus.Done, Item(rename.Target, existing.IsFolder));
    }

    /// <summary>The folder rules of a folder renamed, ready to follow it; why they can't.</summary>
    private async Task<(FolderRuleMove? Move, FileOperationResult? Refused)> BeginRuleMoveAsync(
        Rename rename,
        FileActor actor,
        CancellationToken cancellationToken
    )
    {
        if (!rename.From.IsFolder || tenant.TenantId is not { } tenantId)
            return (null, null);
        var begun = await rules.BeginMoveAsync(
            tenantId,
            new FolderMove(rename.From.Canonical, rename.TargetPath),
            keepAccess: false,
            actor.AccountId,
            cancellationToken
        );
        if (begun.Status == AccessStatus.Ok)
            return (begun.Value, null);
        return (
            null,
            FileOperationResult.Fail(
                FileOperationStatus.Conflict,
                begun.Problem is not null
                    ? $"“{rename.Name}” can't be used here: folder rules are set for a folder of that name. "
                        + $"An administrator can remove them or point them elsewhere (Folder access)."
                    : begun.Errors?.Values.SelectMany(e => e).FirstOrDefault()
                        ?? "The folder's rules can't follow it there."
            )
        );
    }

    /// <summary>
    /// The rename on the disk, then what SFE keeps by path moved after it: why not (the rules' move undone), or null.
    /// </summary>
    private async Task<FileOperationResult?> RenameOnDiskAsync(
        Rename rename,
        FolderRuleMove? ruleMove,
        FileActor actor,
        CancellationToken cancellationToken
    )
    {
        var (from, target, _, name) = rename;
        try
        {
            await DiskMoves.MoveAsync(from.Full, target, from.IsFolder, rename.CaseOnly, cancellationToken);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            if (ruleMove is not null)
                await ruleMove.AbortAsync(CancellationToken.None);
            logger.LogWarning(ex, "{Account} could not rename {Path} to {Name}", actor.Name, from.Canonical, name);
            return File.Exists(target) || (!rename.CaseOnly && Directory.Exists(target))
                ? FileOperations.Exists(name)
                : FileOperations.DiskFailure(ex, $"“{Path.GetFileName(from.Full)}” could not be renamed");
        }

        // The disk has changed: what follows can't undo it, so it no longer stops when the person leaves.
        await moves.MoveAsync(from.Full, target, from.IsFolder, CancellationToken.None);
        if (ruleMove is not null)
            await ruleMove.CompleteAsync(CancellationToken.None);
        moves.Renamed(actor, from.Full, target, from.IsFolder);
        return null;
    }

    private LibraryItem Item(string full, bool isFolder) =>
        browser.ToItem(isFolder ? new DirectoryInfo(full) : new FileInfo(full))!;

    private static string ParentOf(string path) =>
        path.LastIndexOf('/') is var slash and >= 0 ? path[..slash] : string.Empty;

    /// <summary>A rename: what is renamed, its new full and relative paths and its new name.</summary>
    private sealed record Rename(ExistingItem From, string Target, string TargetPath, string Name)
    {
        /// <summary>On Windows "photo.jpg" → "Photo.jpg" is one file: allowed (through a temporary name).</summary>
        public bool CaseOnly => LibraryPaths.PathComparer.Equals(From.Full, Target);
    }
}

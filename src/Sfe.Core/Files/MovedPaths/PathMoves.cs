using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Tagging;

namespace Otools.Net.Sfe.Core.Files.MovedPaths;

/// <summary>
/// The one place where what SFE keeps by path follows a file or folder renamed or moved on the disk
/// (agents/docs/features/path-moves.md): the index rows (<see cref="IndexRowMoves"/>, so tags stay on their files),
/// the library's settings naming folders, task schedules, default tags and previous versions
/// (<see cref="LibraryPathMoves"/>), quick links, home folders and recent files (<see cref="AccountPathMoves"/>), the
/// thumbnail and trickplay caches (<see cref="PreviewCacheMoves"/>), the listings kept, the tag counts. Folder rules
/// are moved around the disk step by <see cref="FolderRuleService.BeginMoveAsync"/>.
/// </summary>
/// <remarks>
/// Called once the disk has changed: nothing here can undo it, so each part is done on its own, and one that fails is
/// logged and left for the next scan (index rows of the old place become missing files, then relink) or for lazy
/// rebuilding (caches).
/// </remarks>
public sealed class PathMoves(
    LibraryPaths paths,
    LibraryBrowser browser,
    TagService tags,
    IndexRowMoves indexRows,
    LibraryPathMoves library,
    AccountPathMoves accounts,
    PreviewCacheMoves caches,
    ILogger<PathMoves> logger
)
{
    /// <summary>
    /// What SFE keeps of <paramref name="from"/> (and below it, for a folder) follows it to <paramref name="to"/>
    /// (full paths inside the library). The disk has changed already.
    /// </summary>
    public async Task MoveAsync(string from, string to, bool isFolder, CancellationToken cancellationToken = default)
    {
        var move = PathMove.Of(paths, from, to, isFolder);
        await TryStepAsync(move, "index rows", () =>
            indexRows.MoveAsync(move.From, move.To, isFolder, cancellationToken)
        );
        if (isFolder)
            await MoveFolderPathsAsync(move, cancellationToken);
        // Moved into another folder: its files get the default tags of their new place.
        await TryStepAsync(move, "default tags of the new place", () =>
            library.ApplyDefaultTagsAsync(move, cancellationToken)
        );
        await TryStepAsync(move, "previous versions", () => library.MoveVersionsAsync(move, cancellationToken));
        await MoveAccountPathsAsync(move, cancellationToken);

        tags.InvalidateFileCounts();
        foreach (
            var folder in new[] { Path.GetDirectoryName(move.From), Path.GetDirectoryName(move.To), move.From, move.To }
        )
        {
            if (folder is not null)
                browser.Invalidate(folder);
        }

        caches.Follow(move);
    }

    /// <summary>
    /// A rename of <paramref name="from"/> to <paramref name="to"/> (full paths) by <paramref name="actor"/>, kept in
    /// the space's activity; what SFE keeps by path follows it through <see cref="MoveAsync"/>.
    /// </summary>
    public void Renamed(FileActor actor, string from, string to, bool isFolder) =>
        library.Renamed(actor, from, to, isFolder);

    /// <summary>
    /// The folder <paramref name="full"/>, emptied by a merge into another and taken off the disk: its index row and
    /// default tags go (what it held went with what SFE knew of each). Settings, schedules and quick links naming it
    /// stay, as for a deleted folder.
    /// </summary>
    public async Task ForgetMergedAsync(string full, CancellationToken cancellationToken = default)
    {
        full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(full));
        await TryForgetMergedAsync(full, cancellationToken);
        browser.Invalidate(Path.GetDirectoryName(full)!);
    }

    /// <summary>The index row and default tags of a folder merged away forgotten; best effort.</summary>
    private async Task TryForgetMergedAsync(string full, CancellationToken cancellationToken)
    {
        try
        {
            await indexRows.ForgetAsync(full, cancellationToken);
            if (paths.ToRelative(full) is { Length: > 0 } relative)
                await library.ForgetDefaultTagsAsync(relative, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(
                ex,
                "The index row of {Folder}, merged into another, stays: the next scan forgets it",
                full
            );
        }
    }

    /// <summary>
    /// The library's settings, task schedules, default tags and activity naming a moved folder or below.
    /// </summary>
    private async Task MoveFolderPathsAsync(PathMove move, CancellationToken cancellationToken)
    {
        await TryStepAsync(move, "settings", () => library.MoveSettingsAsync(move, cancellationToken));
        await TryStepAsync(move, "task schedules", () => library.MoveSchedulesAsync(move, cancellationToken));
        await TryStepAsync(move, "default tags", () => library.MoveDefaultTagsAsync(move, cancellationToken));
        await TryStepAsync(move, "activity", () => library.MoveActivityAsync(move, cancellationToken));
    }

    /// <summary>
    /// What accounts keep by path here: quick links, home folders (of a folder), folder orders, recent files, public
    /// shares.
    /// </summary>
    private async Task MoveAccountPathsAsync(PathMove move, CancellationToken cancellationToken)
    {
        await TryStepAsync(move, "quick links", () => accounts.MoveQuickLinksAsync(move, cancellationToken));
        await TryStepAsync(move, "home folders", () => accounts.MoveHomeFoldersAsync(move, cancellationToken));
        await TryStepAsync(move, "folder orders", () => accounts.MoveFolderOrdersAsync(move, cancellationToken));
        await TryStepAsync(move, "recent files", () => accounts.MoveRecentFilesAsync(move, cancellationToken));
        await TryStepAsync(move, "public shares", () => accounts.MoveSharesAsync(move, cancellationToken));
    }

    /// <summary>One part of a move, done on its own: a failure is logged and the next part goes on.</summary>
    private async Task TryStepAsync(PathMove move, string what, Func<Task> step)
    {
        try
        {
            await step();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(
                ex,
                "The {What} of {From} could not follow it to {To}",
                what,
                move.FromRelative,
                move.ToRelative
            );
        }
    }
}

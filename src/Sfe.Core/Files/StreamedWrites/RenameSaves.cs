using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Files.TrashBin;
using Otools.Net.Sfe.Core.Files.Writing;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Files.StreamedWrites;

/// <summary>
/// A save by rename (agents/docs/features/webdav-server.md, MOVE): an editor writes a temporary file, then moves it
/// over the file it edits (gedit and LibreOffice through GVfs, davfs2). The file edited keeps its index row, so its
/// tags, rating and favourites stay, and its old content becomes a previous version, as a PUT over it would; the
/// temporary file's row goes. The callers check rights and folder rules.
/// </summary>
public sealed class RenameSaves(
    LibraryPaths paths,
    ScanCoordinator scans,
    ContentSwaps swaps,
    TrashIndex index,
    ILogger<RenameSaves> logger
)
{
    /// <summary>
    /// The file <paramref name="source"/> moved over the file <paramref name="target"/> of the same folder (library
    /// paths), the old content kept as a previous version when <paramref name="keepVersion"/> (never an empty one):
    /// Replaced with the version's trash entry, or why not.
    /// </summary>
    public async Task<(StreamedStatus Status, int? TrashId)> SaveAsync(
        string source,
        string target,
        bool keepVersion,
        FileActor actor
    )
    {
        if (Resolve(source) is not { } from || Resolve(target) is not { } to)
            return (StreamedStatus.NotFound, null);
        var there = new FileInfo(to.Full);
        if (there.LinkTarget is not null || there.IsReadOnly || new FileInfo(from.Full).LinkTarget is not null)
            return (StreamedStatus.Unwritable, null);
        using var operation = scans.TryBeginOperation(from.Full, to.Full);
        if (operation is null)
            return (StreamedStatus.ScanRunning, null);
        try
        {
            var keep = keepVersion && there.Length > 0;
            var trashId = await swaps.PutInPlaceAsync(from.Full, to.Full, to.Canonical, keep, actor);
            await ForgetSourceRowAsync(from);
            await swaps.RefreshAsync(to.Full, to.Canonical);
            logger.LogInformation(
                "{Account} saved {Path} by renaming {Source} over it",
                actor.Name,
                to.Canonical,
                from.Canonical
            );
            return (StreamedStatus.Replaced, trashId);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "{Account} could not save {Path} by renaming over it", actor.Name, to.Canonical);
            return (StreamedStatus.Failed, null);
        }
    }

    private async Task ForgetSourceRowAsync((string Full, string Canonical) source)
    {
        try
        {
            await index.ForgetRowsAsync(source.Full);
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "The index row of {Path} could not be forgotten: the next scan does",
                source.Canonical
            );
        }
    }

    private (string Full, string Canonical)? Resolve(string path) =>
        paths.TryResolve(path, out var full) && paths.ToRelative(full) is { Length: > 0 } canonical && File.Exists(full)
            ? (full, canonical)
            : null;
}

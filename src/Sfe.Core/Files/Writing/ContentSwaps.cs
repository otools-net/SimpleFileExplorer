using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Files.TrashBin;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Library;

namespace Otools.Net.Sfe.Core.Files.Writing;

/// <summary>
/// New content put in place of a library file's (agents/docs/features/previous-versions.md): the old content kept in
/// the trash as a previous version, the new one swapped in whole, the file's index row kept (its tags, rating and
/// favourites stay) and refreshed, the listings told. Shared by the editors' saves
/// (<see cref="TextFiles.FileContent"/>) and the network drive's. The callers hold the scan gate.
/// </summary>
public sealed class ContentSwaps(
    Trash trash,
    TrashPurge purge,
    DirectoryIndexer indexer,
    LibraryBrowser browser,
    ILogger<ContentSwaps> logger
)
{
    /// <summary>
    /// Tries of a replace refused because the file is in use (an editor or a scan reading it), and the wait between
    /// them.
    /// </summary>
    private const int InUseAttempts = 3;
    private static readonly TimeSpan InUseDelay = TimeSpan.FromMilliseconds(250);

    /// <summary>
    /// A copy of <paramref name="full"/> (<paramref name="canonical"/> in the library) kept in the trash as its
    /// previous version: its entry.
    /// </summary>
    /// <exception cref="IOException">The disk refused.</exception>
    /// <exception cref="UnauthorizedAccessException">The server's account may not read it or write to the
    /// trash.</exception>
    internal Task<int> CopyPreviousAsync(
        string full,
        string canonical,
        FileActor actor,
        CancellationToken cancellationToken
    ) => trash.CopyInAsync(full, canonical, actor, cancellationToken);

    /// <summary>
    /// The new content <paramref name="temporary"/> (beside the file) in place of <paramref name="full"/>, at once
    /// (retried while the file is in use).
    /// </summary>
    internal static async Task ReplaceAsync(string temporary, string full)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                // Windows keeps the file's creation time, attributes and permissions; elsewhere a rename over it.
                File.Replace(temporary, full, destinationBackupFileName: null, ignoreMetadataErrors: true);
                return;
            }
            catch (IOException) when (attempt < InUseAttempts && File.Exists(temporary))
            {
                await Task.Delay(InUseDelay);
            }
        }
    }

    /// <summary>
    /// The complete file <paramref name="ready"/> (beside it, in the same folder) put in place of
    /// <paramref name="full"/>. With <paramref name="keepVersion"/>, the old content is first moved into the trash as
    /// a previous version (nothing copied; put back when the new one can't take its place): the result is its entry.
    /// Without, the old content is replaced. The index row is the caller's to refresh (<see cref="RefreshAsync"/>).
    /// </summary>
    /// <exception cref="IOException">The disk refused; the old content is where it was.</exception>
    /// <exception cref="UnauthorizedAccessException">The server's account may not write there.</exception>
    internal async Task<int?> PutInPlaceAsync(
        string ready,
        string full,
        string canonical,
        bool keepVersion,
        FileActor actor
    )
    {
        if (!keepVersion)
        {
            await ReplaceAsync(ready, full);
            return null;
        }
        // Moved before the new content comes: from here on, nothing may stop halfway.
        var (id, stored) = await trash.MoveVersionInAsync(full, canonical, actor, CancellationToken.None);
        try
        {
            File.Move(ready, full);
            return id;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(
                ex,
                "The new content of {Path} could not take its place: the old one is put back",
                canonical
            );
            await trash.TakeBackVersionAsync(id, stored, full);
            throw;
        }
    }

    /// <summary>A previous version kept for a save that then failed, taken back from the trash; best effort.</summary>
    internal async Task ForgetPreviousAsync(int trashId)
    {
        try
        {
            await purge.PurgeAsync(trashId, null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Could not take back the previous version kept in the trash ({Id})", trashId);
        }
    }

    /// <summary>
    /// The file's index row takes its new content (best effort: the next scan does it otherwise) and the listings of
    /// its folder are told.
    /// </summary>
    internal async Task RefreshAsync(string full, string canonical)
    {
        try
        {
            // Saved: what follows can't undo it, so it no longer stops when the person leaves.
            await indexer.RefreshFileAsync(full, CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "The index could not take the new content of {Path}: the next scan does", canonical);
        }
        browser.Invalidate(Path.GetDirectoryName(full)!);
    }

    /// <summary>Deletes a temporary file left by a save that failed; best effort.</summary>
    internal void TryDelete(string file)
    {
        try
        {
            if (File.Exists(file))
                File.Delete(file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Could not delete the temporary file {File}", file);
        }
    }
}

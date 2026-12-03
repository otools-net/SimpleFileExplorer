using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Tagging;

namespace Otools.Net.Sfe.Core.Files.TrashBin;

/// <summary>
/// What the trash tells others when it changes: an entry came in or left (the change feed, the storage bar), and a
/// folder of the library changed (its listing, the tags' file counts).
/// </summary>
public sealed class TrashChanges(LibraryBrowser browser, TagService tags, ILogger<Trash> logger)
{
    private long _entryChanges;

    /// <summary>
    /// Raised when an entry comes in or leaves (deleted, restored, purged), on that thread; for the change feed.
    /// </summary>
    public event Action? EntriesChanged;

    /// <summary>
    /// How many times an entry came in or left since the start: a figure that moves when the trash's files took or
    /// freed space (the storage bar's cache, agents/docs/features/storage-usage.md).
    /// </summary>
    public long EntryChanges => Interlocked.Read(ref _entryChanges);

    internal void TellEntriesChanged()
    {
        Interlocked.Increment(ref _entryChanges);
        TryTellListeners();
    }

    /// <summary>The listeners of <see cref="EntriesChanged"/> told; one failing is only logged.</summary>
    private void TryTellListeners()
    {
        try
        {
            EntriesChanged?.Invoke();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "A listener of the trash's changes failed");
        }
    }

    /// <summary>The folder of <paramref name="full"/> listed again; the tags' file counts counted again.</summary>
    internal void FolderChanged(string full)
    {
        if (Path.GetDirectoryName(full) is { } parent)
            browser.Invalidate(parent);
        tags.InvalidateFileCounts();
    }
}

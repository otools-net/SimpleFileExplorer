namespace Otools.Net.Sfe.Core.Indexing;

/// <summary>The counts of a scan, described in words for the task list and the run history.</summary>
/// <param name="Directories">Folders scanned.</param>
/// <param name="Queued">Folders found and still waiting to be scanned (0 once the scan has ended).</param>
/// <param name="Files">New or changed files written to the index.</param>
/// <param name="Removed">Files and folders removed from the index.</param>
/// <param name="Relinked">Missing files found again and given back their tags.</param>
/// <param name="Errors">Folders or files that could not be read.</param>
internal readonly record struct ScanCounts(
    int Directories,
    int Queued,
    int Files,
    int Removed,
    int Relinked,
    int Errors
)
{
    /// <summary>The counts of a scan that has ended.</summary>
    public static ScanCounts Of(ScanProgress progress)
    {
        var relinked = progress.Relink?.Relinked ?? 0;
        return new(progress.Directories, 0, progress.Files, progress.Removed, relinked, progress.Errors);
    }

    /// <summary>The counts of a scan running now.</summary>
    public static ScanCounts Of(ScanStatus status)
    {
        var (directories, queued, files) = (status.DirectoriesScanned, status.DirectoriesQueued, status.FilesIndexed);
        return new(directories, queued, files, status.Removed, status.Relinked, status.Errors);
    }

    /// <summary>The counts in words: folders and files always, the others only above zero.</summary>
    public string Describe()
    {
        string?[] parts =
        [
            $"{Directories:N0} folders scanned",
            Queued > 0 ? $"{Queued:N0} waiting" : null,
            $"{Files:N0} files indexed",
            Removed > 0 ? $"{Removed:N0} removed" : null,
            Relinked > 0 ? $"{Relinked:N0} moved files relinked" : null,
            Errors > 0 ? $"{Errors:N0} errors" : null,
        ];
        return string.Join(", ", parts.OfType<string>());
    }
}

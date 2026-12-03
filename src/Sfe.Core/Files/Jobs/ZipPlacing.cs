using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Files.Jobs;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Library;

namespace Otools.Net.Sfe.Core.Files;

/// <summary>
/// The zip a compression (<see cref="JobCompressions"/>) wrote, given its name in the target (a clash asked) and
/// indexed.
/// </summary>
public sealed class ZipPlacing(
    LibraryClashes clashes,
    ScanCoordinator scans,
    PartialItems partials,
    DirectoryIndexer indexer,
    LibraryBrowser browser,
    ILogger<FileJobs> logger
)
{
    /// <summary>
    /// Gives the whole zip its name in the target (a clash asked, or answered by the request); the full path it took,
    /// or why not (the partial file gone).
    /// </summary>
    internal async Task<(string? Destination, FileJobItem? Refusal)> PlaceAsync(
        CompressionRun run,
        string partial,
        CancellationToken cancellationToken
    )
    {
        var (finalName, clash, _) = await clashes.ClashAsync(
            run.Job,
            new ClashCheck
            {
                Path = run.Label,
                Source = partial,
                IsFolder = false,
                TargetPath = run.TargetPath,
                TargetFull = run.TargetFull,
                Name = run.Name,
            },
            cancellationToken
        );
        if (clash is not null)
        {
            partials.RemoveFile(partial);
            return (null, clash);
        }
        var destination = Path.Combine(run.TargetFull, finalName!);
        using var place = scans.TryBeginOperation(destination);
        if (place is null)
        {
            partials.RemoveFile(partial);
            return (null, LibraryClashes.ScanRunning(run.Label));
        }
        File.Move(partial, destination);
        return (destination, null);
    }

    /// <summary>The zip at <paramref name="destination"/> indexed; a failure leaves it to the next scan.</summary>
    internal async Task IndexAsync(CompressionRun run, string destination)
    {
        try
        {
            browser.Invalidate(run.TargetFull);
            await indexer.IndexFilesAsync([destination], CancellationToken.None);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "The zip {Path} could not be indexed: the next scan does", destination);
        }
    }
}

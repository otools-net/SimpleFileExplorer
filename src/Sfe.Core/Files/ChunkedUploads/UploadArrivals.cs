using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Activity;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Files.FileChanges;
using Otools.Net.Sfe.Core.Files.Quotas;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Library;

namespace Otools.Net.Sfe.Core.Files.ChunkedUploads;

/// <summary>
/// A finished upload announced: counted in its home folder, indexed at once, the listings told, the upload logged and
/// kept in the activity.
/// </summary>
public sealed class UploadArrivals(
    DirectoryIndexer indexer,
    LibraryBrowser browser,
    ActivityRecorder activity,
    SpaceQuotas quotas,
    ILogger<Uploads> logger
)
{
    /// <summary>The upload counted in the home folder that holds <paramref name="destination"/>.</summary>
    internal void Counted(UploadInfo upload, string destination) => quotas.Wrote(destination, upload.Size);

    /// <summary>
    /// Indexed at once (with the folders made on the way), so that it shows as indexed and can be tagged; best effort:
    /// the next scan does it otherwise.
    /// </summary>
    internal async Task TryIndexAsync(string destination, CancellationToken cancellationToken)
    {
        try
        {
            await indexer.IndexFilesAsync([destination], cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "The upload {Path} could not be indexed: the next scan does", destination);
        }
    }

    /// <summary>
    /// The listings that changed told (the folder of <paramref name="destination"/>, and the parent of the first folder
    /// <paramref name="created"/> on the way), the upload logged: the file as the library shows it.
    /// </summary>
    internal FileOperationResult Landed(
        UploadInfo upload,
        string destination,
        IReadOnlyList<string> created,
        FileActor actor
    )
    {
        browser.Invalidate(Path.GetDirectoryName(destination)!);
        if (created.Count > 0 && Path.GetDirectoryName(created[0]) is { } top)
            browser.Invalidate(top);
        var item = browser.ToItem(new FileInfo(destination))!;
        logger.LogInformation("{Account} uploaded {Path} ({Size} bytes)", actor.Name, item.Path, upload.Size);
        activity.Item(ActivityKind.Added, actor, new ActivityItem(destination, IsFolder: false));
        return new FileOperationResult(FileOperationStatus.Done, item);
    }
}

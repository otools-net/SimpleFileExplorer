using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Connections.Previews;

namespace Otools.Net.Sfe.Core.Indexing;

/// <summary>The health flags of the files a scan writes (<see cref="FileHealthCheck"/>).</summary>
public sealed partial class DirectoryIndexer
{
    /// <summary>
    /// The file's <see cref="FileHealthFlags"/>: its name, and the first bytes of a picture, video or audio file. Those
    /// come from the fingerprint when it was just made (<paramref name="start"/>); otherwise they are read here, once
    /// (a file unchanged since a scan before the flags existed, or scans not making fingerprints).
    /// </summary>
    /// <returns>null when the first bytes could not be read: the next scan tries again.</returns>
    private async Task<int?> CheckHealthAsync(FileInfo file, byte[]? start, CancellationToken cancellationToken)
    {
        var flags = FileHealthCheck.NameFlags(file.Name);
        // An empty file has no content to judge: "s:=0" finds those.
        if (file.Length == 0 || !FileHealthCheck.ChecksContent(file.Extension))
            return flags;

        start ??= await TryReadStartAsync(file.FullName, cancellationToken);
        if (start is null)
            return null;
        var length = (int)Math.Min(file.Length, start.Length);
        return flags | FileHealthCheck.ContentFlags(file.Extension, start.AsSpan(0, length));
    }

    private async Task<byte[]?> TryReadStartAsync(string file, CancellationToken cancellationToken)
    {
        try
        {
            return await ReadStartAsync(file, cancellationToken);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Cannot read the start of {File}", file);
            return null;
        }
    }

    private static async Task<byte[]> ReadStartAsync(string file, CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(
            file,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete,
            bufferSize: 1,
            FileOptions.Asynchronous
        );
        var start = new byte[MediaSniffer.StartLength];
        await stream.ReadAtLeastAsync(start, start.Length, throwOnEndOfStream: false, cancellationToken);
        return start;
    }
}

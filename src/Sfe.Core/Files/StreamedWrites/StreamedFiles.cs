using System.Buffers;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Core.Files.DiskAccess;
using Otools.Net.Sfe.Core.Files.FileChanges;
using Otools.Net.Sfe.Core.Files.Jobs;
using Otools.Net.Sfe.Core.Files.Quotas;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Files.StreamedWrites;

/// <summary>
/// Files written into the library from a stream of unknown length (the network drive's <c>PUT</c>,
/// agents/docs/features/webdav-server.md): checked before anything is read (the folder, the name, the size allowed,
/// the free space), written into a <c>name.sfe-partial</c> beside the final name with 1 MB buffers, the free space
/// checked again as it grows, then placed by <see cref="StreamedPlacing"/>. The callers check rights and folder
/// rules.
/// </summary>
public sealed class StreamedFiles(
    LibraryPaths paths,
    NewNameChecks names,
    IndexPathLength pathLength,
    LibraryBrowser browser,
    SpaceQuotas quotas,
    IOptionsMonitor<SfeOptions> options,
    ILogger<StreamedFiles> logger
)
{
    private const int BufferSize = 1024 * 1024;

    /// <summary>
    /// Why a file named <paramref name="name"/> of <paramref name="length"/> bytes (null: unknown) can't be written
    /// into the folder <paramref name="parent"/>, else the partial file it is written into.
    /// </summary>
    public async Task<(StreamedStatus Status, StreamedFile? File)> BeginAsync(
        string parent,
        string name,
        long? length,
        CancellationToken cancellationToken
    )
    {
        if (
            LibraryPaths.NormalizeRelative(parent) is not { } parentPath
            || !paths.TryResolve(parentPath, out var folder)
            || !Directory.Exists(folder)
        )
        {
            return (StreamedStatus.NotFound, null);
        }
        if (names.Check(parentPath, name) is { Error: not null })
            return (StreamedStatus.Invalid, null);
        var target = Path.Join(folder, name);
        if (Directory.Exists(target))
            return (StreamedStatus.IsFolder, null);
        if (await pathLength.LimitAsync(cancellationToken) is { } limit && target.Length > limit)
            return (StreamedStatus.Invalid, null);
        if (Refusal(folder, length ?? 0) is { } refused)
            return (refused, null);
        if (await OverQuotaAsync(target, length ?? 0, cancellationToken))
            return (StreamedStatus.NoRoom, null);
        return Open(folder, target, paths.ToRelative(target)!, name);
    }

    /// <summary>
    /// <paramref name="body"/> written into <paramref name="file"/> to its end, then the partial file closed: done, or
    /// refused once it passes the size allowed or the free space (the caller disposes the file, which removes it).
    /// </summary>
    /// <exception cref="IOException">The disk refused, or the client stopped sending.</exception>
    public async Task<StreamedStatus> WriteAsync(StreamedFile file, Stream body, CancellationToken cancellationToken)
    {
        var buffer = ArrayPool<byte>.Shared.Rent(BufferSize);
        try
        {
            var stream = file.Stream ?? throw new InvalidOperationException("The file is closed.");
            var nextCheck = JobPaths.FreeSpaceStep;
            int read;
            while ((read = await body.ReadAsync(buffer.AsMemory(0, BufferSize), cancellationToken)) > 0)
            {
                await stream.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                file.Add(read);
                if (file.Written < nextCheck && !OverMaximum(file.Written))
                    continue;
                nextCheck = file.Written + JobPaths.FreeSpaceStep;
                if (Refusal(Path.GetDirectoryName(file.Target)!, 0) is { } refused)
                    return refused;
                if (await OverQuotaAsync(file.Target, file.Written, cancellationToken))
                    return StreamedStatus.NoRoom;
                if (OverMaximum(file.Written))
                    return StreamedStatus.TooLarge;
            }
            // A body of unknown length shorter than a step is checked once, whole.
            if (await OverQuotaAsync(file.Target, file.Written, cancellationToken))
                return StreamedStatus.NoRoom;
            await file.CloseAsync(cancellationToken);
            return StreamedStatus.Done;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    /// <summary>The partial file made (never one another writer has) and shown as being written.</summary>
    private (StreamedStatus, StreamedFile?) Open(string folder, string target, string canonical, string name)
    {
        try
        {
            var partial = PartialItems.FreeName(folder, name);
            var stream = new FileStream(partial, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, true);
            var progress = browser.Writing.Begin(partial, name, 0);
            browser.Invalidate(folder);
            return (StreamedStatus.Done, new StreamedFile(target, canonical, partial, stream, progress));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Could not start writing {Path}", canonical);
            return (StreamedStatus.Failed, null);
        }
    }

    /// <summary>Why <paramref name="length"/> more bytes can't go into <paramref name="folder"/>.</summary>
    private StreamedStatus? Refusal(string folder, long length)
    {
        if (OverMaximum(length))
            return StreamedStatus.TooLarge;
        var margin = JobPaths.Margin(options.CurrentValue);
        return DiskSpace.FreeBytes(folder) is { } free && free - length < margin ? StreamedStatus.NoRoom : null;
    }

    /// <summary>
    /// Whether <paramref name="length"/> bytes at <paramref name="target"/> would pass the storage limit of a home
    /// folder holding it (agents/docs/features/quotas.md); a file written over counts only for what it adds.
    /// </summary>
    private async Task<bool> OverQuotaAsync(string target, long length, CancellationToken cancellationToken)
    {
        var there = new FileInfo(target);
        var adds = length - (there.Exists ? there.Length : 0);
        return await quotas.RefusalAsync(target, adds, null, cancellationToken) is not null;
    }

    private bool OverMaximum(long length) =>
        options.CurrentValue.Files.Uploads.MaxFileSizeMegabytes is > 0 and var max && length > max * 1024L * 1024;
}

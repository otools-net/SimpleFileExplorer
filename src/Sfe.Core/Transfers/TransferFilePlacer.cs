using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Files.Jobs;
using Otools.Net.Sfe.Core.Transfers.Jobs;

namespace Otools.Net.Sfe.Core.Transfers;

/// <summary>
/// One file placed at the target by a transfer or a sync run: its size checked against the largest file a connection
/// takes, the target's free space checked, then written and verified (<see cref="TransferFileWriter"/>), told to the
/// target (the library indexes it) and given the source's tags.
/// </summary>
internal sealed class TransferFilePlacer(JobRun job, TransferSides sides, int? maxFileMegabytes, ILogger logger)
{
    private readonly TransferFileWriter _writer = new(job, sides.Source, sides.Target);

    private ITransferEndpoint Source => sides.Source;
    private ITransferEndpoint Target => sides.Target;

    /// <summary>
    /// Writes <paramref name="file"/> as <paramref name="name"/> into <paramref name="into"/>; the file written. A
    /// <see cref="RemoteStorageException"/> when it is too large, has no room, or failed.
    /// </summary>
    public async Task<TransferEntry> PlaceAsync(
        TransferEntry file,
        string into,
        string name,
        CancellationToken cancellationToken
    )
    {
        CheckSize(file);
        job.BytesTotal += file.Size ?? 0;
        await CheckRoomAsync(file, into, cancellationToken);
        var written = await _writer.WriteAsync(file, into, name, cancellationToken);
        await Target.AfterWriteAsync(written, cancellationToken);
        await TryCarryTagsAsync(file, written, cancellationToken);
        return written;
    }

    /// <summary>
    /// The source file's tags given to the file written (before a move takes the source away). Never fails the file:
    /// a target without an index row of it (a connection this library doesn't index yet) gets none, which is logged.
    /// </summary>
    private async Task TryCarryTagsAsync(TransferEntry file, TransferEntry written, CancellationToken cancellationToken)
    {
        try
        {
            await TagAsync(file, written, cancellationToken);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            logger.LogWarning(error, "The tags of “{Name}” could not be given to its copy", file.Name);
        }
    }

    private async Task TagAsync(TransferEntry file, TransferEntry written, CancellationToken cancellationToken)
    {
        var tags = await Source.TagsAsync(file, cancellationToken);
        if (tags.Count > 0 && !await Target.TagAsync(written, tags, cancellationToken))
            logger.LogWarning("“{Name}” arrived without its tags: the index holds no row of it yet", written.Name);
    }

    /// <summary>A file going into a connection is no larger than the space allows (refused before reading).</summary>
    private void CheckSize(TransferEntry file)
    {
        if (maxFileMegabytes is { } max && file.Size > max * 1024L * 1024)
        {
            throw new RemoteStorageException(
                RemoteErrorKind.TooLarge,
                $"“{file.Name}” is larger than the {max:N0} MB a file may have here."
            );
        }
    }

    /// <summary>The target's free space, when it tells, takes the file.</summary>
    private async Task CheckRoomAsync(TransferEntry file, string into, CancellationToken cancellationToken)
    {
        var space = await Target.FreeSpaceAsync(into, cancellationToken);
        if (space.FreeBytes is { } free && file.Size is { } size && free < size)
        {
            throw new RemoteStorageException(
                RemoteErrorKind.TooLarge,
                $"There is not enough free space for “{file.Name}” ({size:N0} bytes, {free:N0} free)."
            );
        }
    }
}

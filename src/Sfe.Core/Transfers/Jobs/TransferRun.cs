using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Files;
using Otools.Net.Sfe.Core.Files.FileChanges;
using Otools.Net.Sfe.Core.Files.Jobs;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Transfers.Jobs;

/// <summary>
/// The walk of one transfer job (<see cref="TransferJobs"/>): each item asked, its folders depth first and page by
/// page as the source lists them (one page per level in memory), each file named at the target (the person's choice
/// on a clash), checked for room, written and verified (<see cref="TransferFileWriter"/>). A move takes each file
/// away from the source once verified (the files of a folder once its listing is read, so that no page shifts), then
/// the folders it emptied. A connection whose sign-in ended is marked and stops the job's remaining items.
/// </summary>
internal sealed class TransferRun(JobRun job, TransferStart start, ILogger logger)
{
    public const string SignInMessage = "The connection must be signed in to again: sign in, then try again.";

    private readonly TransferFilePlacer _placer = new(
        job,
        new TransferSides(start.Source, start.Target),
        start.MaxFileMegabytes,
        logger
    );
    private TransferTally _tally = new();
    private bool _signInEnded;

    private bool Move => start.Kind == FileJobKind.Move;
    private ITransferEndpoint Source => start.Source;
    private ITransferEndpoint Target => start.Target;

    /// <summary>The target folder, as the target names it; null when it is not there (or can't be reached).</summary>
    public async Task<string?> TargetFolderAsync(CancellationToken cancellationToken)
    {
        if (Normalize(start.To.Path, start.To.ConnectionId) is not { } folder)
            return null;
        try
        {
            return await Target.GetAsync(folder, cancellationToken) is { IsFolder: true } found ? found.Path : null;
        }
        catch (RemoteStorageException failure)
        {
            await FailedAsync(failure, cancellationToken);
            return null;
        }
    }

    /// <summary>The result of an item when the target folder is missing.</summary>
    public FileJobItem NoTarget(string path) =>
        _signInEnded
            ? new FileJobItem(path, null, FileOperationStatus.Failed, SignInMessage)
            : new FileJobItem(path, null, FileOperationStatus.NotFound, "The folder they would go to was not found.");

    /// <summary>Transfers one asked item into <paramref name="folder"/>; its result.</summary>
    public async Task<FileJobItem> ItemAsync(string path, string folder, CancellationToken cancellationToken)
    {
        if (_signInEnded)
            return new FileJobItem(path, null, FileOperationStatus.Failed, SignInMessage);
        _tally = new TransferTally();
        try
        {
            return await TransferAsync(path, folder, cancellationToken);
        }
        catch (RemoteStorageException failure)
        {
            await FailedAsync(failure, cancellationToken);
            var message = failure.Kind == RemoteErrorKind.CredentialsEnded ? SignInMessage : failure.Message;
            return new FileJobItem(path, null, TransferStatuses.Of(failure.Kind), message);
        }
    }

    private async Task<FileJobItem> TransferAsync(string path, string folder, CancellationToken cancellationToken)
    {
        var entry = Normalize(path, start.FromConnection) is { Length: > 0 } asked
            ? await Source.GetAsync(asked, cancellationToken)
            : null;
        if (entry is null)
            return new FileJobItem(path, null, FileOperationStatus.NotFound, "It was not found.");
        if (TransferSamePlace.Refusal(start, path, entry, folder) is { } refused)
            return refused;

        var (name, leftOut, merged) = await NameAsync(path, entry, folder, cancellationToken);
        if (leftOut is { Status: FileOperationStatus.Done })
            return await AlreadyThereAsync(path, entry, leftOut.NewPath!, cancellationToken);
        if (leftOut is not null)
            return leftOut;
        var placed = entry.IsFolder
            ? await FolderAsync(entry, folder, name!, cancellationToken)
            : await TopFileAsync(entry, folder, name!, cancellationToken);
        var result = _tally.Result(path, placed, merged);
        if (result.Status == FileOperationStatus.Done)
            Log(entry.Path, placed!);
        return result;
    }

    /// <summary>An asked file a retry finds at the target, written before: (a move) its source taken away.</summary>
    private async Task<FileJobItem> AlreadyThereAsync(
        string path,
        TransferEntry file,
        string placed,
        CancellationToken cancellationToken
    )
    {
        if (Move)
            await RemoveSourceAsync(file, cancellationToken);
        return _tally.Result(path, placed);
    }

    /// <summary>An asked file: written, then (a move) taken away from the source.</summary>
    private async Task<string?> TopFileAsync(
        TransferEntry file,
        string folder,
        string name,
        CancellationToken cancellationToken
    )
    {
        if (await FileAsync(file, folder, name, cancellationToken) is not { } written)
            return null;
        if (Move)
            await RemoveSourceAsync(file, cancellationToken);
        return written.Path;
    }

    /// <summary>A folder made at the target (or the one there), then what it holds, page after page.</summary>
    private async Task<string> FolderAsync(
        TransferEntry folder,
        string into,
        string name,
        CancellationToken cancellationToken
    )
    {
        var made = await Target.CreateFolderAsync(into, name, cancellationToken);
        var moved = new List<TransferEntry>();
        await foreach (var child in Source.ListAsync(folder.Path, cancellationToken))
            await ChildAsync(child, made.Path, moved, cancellationToken);
        if (Move)
            await EmptyAsync(folder, moved, cancellationToken);
        return made.Path;
    }

    /// <summary>A file or folder below an item; what fails is tallied and the walk goes on.</summary>
    private async Task ChildAsync(
        TransferEntry child,
        string into,
        List<TransferEntry> moved,
        CancellationToken cancellationToken
    )
    {
        try
        {
            await PlaceChildAsync(child, into, moved, cancellationToken);
        }
        catch (RemoteStorageException failure) when (failure.Kind != RemoteErrorKind.CredentialsEnded)
        {
            logger.LogWarning("{Account} could not transfer {Path}: {Problem}", Who, child.Path, failure.Message);
            _tally.Fail(failure);
        }
    }

    private async Task PlaceChildAsync(
        TransferEntry child,
        string into,
        List<TransferEntry> moved,
        CancellationToken cancellationToken
    )
    {
        var (name, leftOut, _) = await NameAsync(child.Path, child, into, cancellationToken);
        if (leftOut is { Status: FileOperationStatus.Done })
            AlreadyThere(child, moved);
        else if (leftOut is not null)
            _tally.LeftOut(leftOut);
        else if (child.IsFolder)
            await FolderAsync(child, into, name!, cancellationToken);
        else if (await FileAsync(child, into, name!, cancellationToken) is not null && Move)
            moved.Add(child);
    }

    /// <summary>A file below an item a retry finds at the target, written before: (a move) taken away later.</summary>
    private void AlreadyThere(TransferEntry child, List<TransferEntry> moved)
    {
        if (Move)
            moved.Add(child);
    }

    /// <summary>A file written at the target and verified; null when it was left out.</summary>
    private async Task<TransferEntry?> FileAsync(
        TransferEntry file,
        string into,
        string name,
        CancellationToken cancellationToken
    )
    {
        if (!file.Downloadable)
        {
            _tally.Skip($"“{file.Name}” was left out: it has no content to transfer (an online document).");
            return null;
        }
        return await _placer.PlaceAsync(file, into, name, cancellationToken);
    }

    /// <summary>
    /// The name the item takes at the target: its own when free, else the person's choice (asked when needed): a free
    /// name, what is there taken away, or a folder's own when merged (CreateFolderAsync then gives the one there); or
    /// the item's result when it is left out.
    /// </summary>
    private async Task<(string? Name, FileJobItem? LeftOut, bool Merged)> NameAsync(
        string path,
        TransferEntry entry,
        string into,
        CancellationToken cancellationToken
    )
    {
        if (await Target.GetAsync(LibraryClashes.Join(into, entry.Name), cancellationToken) is not { } existing)
            return (entry.Name, null, false);
        if (TransferSamePlace.IsItself(start, entry, existing))
            return (await Target.FreeNameAsync(into, entry.Name, entry.IsFolder, cancellationToken), null, false);
        if (start.Retry && WrittenBefore(entry, existing))
        {
            return entry.IsFolder
                ? (entry.Name, null, false)
                : (null, new FileJobItem(path, existing.Path, FileOperationStatus.Done), false);
        }

        var canMerge = entry.IsFolder && existing.IsFolder;
        var conflict = new FileJobConflict(Side(entry), Side(existing), CanReplace: true, canMerge);
        var choice = await job.ChooseAsync(conflict, cancellationToken);
        if (choice == ConflictChoice.KeepBoth)
            return (await Target.FreeNameAsync(into, entry.Name, entry.IsFolder, cancellationToken), null, false);
        return choice switch
        {
            ConflictChoice.Skip => (null, LeftOut(path, entry.Name), false),
            ConflictChoice.Merge when canMerge => (existing.Name, null, true),
            _ => await ReplaceAsync(path, entry.Name, existing, cancellationToken),
        };
    }

    private async Task<(string? Name, FileJobItem? LeftOut, bool Merged)> ReplaceAsync(
        string path,
        string name,
        TransferEntry existing,
        CancellationToken cancellationToken
    )
    {
        try
        {
            await Target.RemoveForReplaceAsync(existing, cancellationToken);
            return (name, null, false);
        }
        catch (RemoteStorageException failure) when (failure.Kind == RemoteErrorKind.Refused)
        {
            return (
                null,
                new FileJobItem(path, null, FileOperationStatus.Forbidden, $"You may not replace “{name}” there."),
                false
            );
        }
    }

    /// <summary>The moved files of a folder taken away, then the folder when nothing is left in it.</summary>
    private async Task EmptyAsync(TransferEntry folder, List<TransferEntry> moved, CancellationToken cancellationToken)
    {
        foreach (var file in moved)
            await RemoveSourceAsync(file, cancellationToken);
        await foreach (var _ in Source.ListAsync(folder.Path, cancellationToken))
            return;
        await RemoveSourceAsync(folder, cancellationToken);
    }

    /// <summary>A moved item taken away from the source (its trash); a failure leaves it there, told.</summary>
    private async Task RemoveSourceAsync(TransferEntry entry, CancellationToken cancellationToken)
    {
        try
        {
            await Source.DeleteSourceAsync(entry, cancellationToken);
        }
        catch (RemoteStorageException failure) when (failure.Kind != RemoteErrorKind.CredentialsEnded)
        {
            _tally.Fail(
                new RemoteStorageException(
                    failure.Kind,
                    $"“{entry.Name}” was copied but stays where it was: {failure.Message}"
                )
            );
        }
    }

    /// <summary>A failure of either side; an ended sign-in marks its connection and stops the next items.</summary>
    private async Task FailedAsync(RemoteStorageException failure, CancellationToken cancellationToken)
    {
        if (failure.Kind != RemoteErrorKind.CredentialsEnded)
            return;
        _signInEnded = true;
        foreach (var id in await TransferSignIns.EndedAsync(start, cancellationToken))
        {
            if (start.SignInEnded is { } mark)
                await mark(id);
        }
    }

    private void Log(string path, string placed) =>
        logger.LogInformation(
            "{Account} {Action} {Path} from {From} to {Place}",
            Who,
            Move ? "moved" : "copied",
            path,
            start.SourceText,
            $"{start.TargetText}: {placed}"
        );

    private string Who => start.Actor.Name;

    /// <summary>
    /// A retry's check that <paramref name="existing"/> is what the failed job wrote: a folder it went into; for a
    /// copy, a file of the same size; for a move, which then deletes its source, the same size AND content hash (a
    /// size alone proves nothing): without hashes the file goes through the conflict question like any other.
    /// </summary>
    private bool WrittenBefore(TransferEntry entry, TransferEntry existing) =>
        entry.IsFolder
            ? existing.IsFolder
            : !existing.IsFolder
                && entry.Size is { } size
                && existing.Size == size
                && (!Move || entry.Hash is { Length: > 0 } hash && string.Equals(existing.Hash, hash, Ordinal));

    private const StringComparison Ordinal = StringComparison.OrdinalIgnoreCase;

    /// <summary>A path of the side: the library's rules or a connection's.</summary>
    private static string? Normalize(string path, int? connection) =>
        connection is null ? LibraryPaths.NormalizeRelative(path) : RemotePaths.Normalize(path);

    private static FileJobItem LeftOut(string path, string name) =>
        new(path, null, FileOperationStatus.Skipped, $"“{name}” was left out: there is one of that name there.");

    private static ClashSide Side(TransferEntry entry) =>
        new(
            entry.Name,
            entry.IsFolder,
            entry.Size,
            entry.Modified is { } date ? new DateTimeOffset(DateTime.SpecifyKind(date, DateTimeKind.Utc)) : null
        );
}

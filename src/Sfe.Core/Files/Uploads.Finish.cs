using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Access;

namespace Otools.Net.Sfe.Core.Files;

/// <summary>
/// The finish of an upload (<see cref="FinishAsync"/>): the file placed in the library, a name taken answered, the file
/// indexed.
/// </summary>
public sealed partial class Uploads
{
    /// <summary>
    /// Puts a fully received upload into the library: the folders of a folder upload are made, a name taken is answered
    /// as <paramref name="conflicts"/> says (<see cref="ConflictChoice.Ask"/>:
    /// <see cref="FileOperationStatus.Exists"/>, to ask the person and finish again), the file is indexed. A skipped
    /// upload is removed.
    /// </summary>
    public async Task<FileOperationResult> FinishAsync(
        string id,
        ConflictChoice conflicts,
        FileActor actor,
        IUploadAccess access,
        CancellationToken cancellationToken = default
    )
    {
        var gate = _gates.GetOrAdd(id, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken);
        try
        {
            return await FinishHeldAsync(id, new FinishRequest(conflicts, actor, access), cancellationToken);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>The finish, under the upload's gate.</summary>
    private async Task<FileOperationResult> FinishHeldAsync(
        string id,
        FinishRequest request,
        CancellationToken cancellationToken
    )
    {
        if (Find(id) is not { } upload || !File.Exists(PartPath(id)))
        {
            return FileOperationResult.Fail(
                FileOperationStatus.NotFound,
                "This upload is not there any more: start it again."
            );
        }

        if (upload.Received != upload.Size || new FileInfo(PartPath(id)).Length != upload.Size)
        {
            return FileOperationResult.Fail(
                FileOperationStatus.Invalid,
                $"“{Base(upload.Name)}” is not fully uploaded yet."
            );
        }
        // The person's access now (it may have changed since the start), and the place still there.
        if (await places.CheckAsync(upload.Target, upload.Name, request.Access) is { Error: { } error })
            return error;
        if (!TryPlace(upload, out var landing, out var blocked))
            return blocked;
        if (IsTaken(landing.Destination))
        {
            if (request.Conflicts == ConflictChoice.KeepBoth)
                landing = landing with { Name = FreeName(landing) };
            else if (await AnswerTakenNameAsync(upload, landing, request, cancellationToken) is { } answered)
                return answered;
        }

        if (await TooLongForTheIndexAsync(landing.Destination, cancellationToken) is { } tooLong)
            return FileOperationResult.Fail(FileOperationStatus.Invalid, tooLong);
        if (MoveIntoPlace(upload, landing, request.Actor) is { } failed)
            return failed;
        Remove(upload);
        await IndexAsync(landing.Destination, cancellationToken);
        return Landed(upload, landing, request.Actor);
    }

    /// <summary>
    /// Where <paramref name="upload"/> lands: its folder, and the folders of a folder upload to make on the way;
    /// refused when the folder is gone or a file is where one of them would go.
    /// </summary>
    private bool TryPlace(
        UploadInfo upload,
        [NotNullWhen(true)] out Landing? landing,
        [NotNullWhen(false)] out FileOperationResult? refusal
    )
    {
        landing = null;
        refusal = null;
        var segments = upload.Name.Split('/');
        if (!paths.TryResolve(upload.Target, out var folder))
        {
            refusal = FileOperationResult.Fail(FileOperationStatus.NotFound, "The folder was not found.");
            return false;
        }

        var folderPath = paths.ToRelative(folder)!;
        var created = new List<string>();
        foreach (var segment in segments[..^1])
        {
            folder = Path.Join(folder, segment);
            folderPath = Join(folderPath, segment);
            if (File.Exists(folder))
            {
                refusal = FileOperationResult.Fail(
                    FileOperationStatus.Exists,
                    $"There is a file named “{segment}” where its folder would go."
                );
                return false;
            }

            if (!Directory.Exists(folder))
                created.Add(folder);
        }

        landing = new Landing(folder, folderPath, segments[^1], created);
        return true;
    }

    private static bool IsTaken(string full) => File.Exists(full) || Directory.Exists(full);

    private static string FreeName(Landing landing) =>
        FileNames.KeepBoth(landing.Name, false, n => IsTaken(Path.Join(landing.Folder, n)))
        ?? throw new IOException("No free name.");

    /// <summary>
    /// A name taken answered by skipping (the upload removed), replacing a file (to the trash, or deleted for good when
    /// deletes are) or asking: what stops the finish, or null once the file is out of the way.
    /// </summary>
    private async Task<FileOperationResult?> AnswerTakenNameAsync(
        UploadInfo upload,
        Landing landing,
        FinishRequest request,
        CancellationToken cancellationToken
    )
    {
        switch (request.Conflicts)
        {
            case ConflictChoice.Skip:
                Remove(upload);
                return FileOperationResult.Fail(
                    FileOperationStatus.Skipped,
                    $"“{landing.Name}” was left out: there is one of that name there."
                );
            case ConflictChoice.Replace when File.Exists(landing.Destination):
                return await ReplaceAsync(landing, request, cancellationToken);
            default:
                return FileOperationResult.Fail(
                    FileOperationStatus.Exists,
                    $"There is already a file or folder named “{landing.Name}” here."
                );
        }
    }

    /// <summary>The file at the landing's place moved to the trash (deleted for good when deletes are).</summary>
    private async Task<FileOperationResult?> ReplaceAsync(
        Landing landing,
        FinishRequest request,
        CancellationToken cancellationToken
    )
    {
        var existingPath = Join(landing.FolderPath, landing.Name);
        var right = trash.AlwaysPermanent ? Rights.DeletePermanently : Rights.DeleteFiles;
        if (!await request.Access.MayAsync(existingPath, right))
        {
            return FileOperationResult.Fail(
                FileOperationStatus.Forbidden,
                $"You may not replace “{landing.Name}” there."
            );
        }

        using var hold = scans.TryBeginOperation(landing.Destination);
        if (hold is null)
            return ScanRunning();
        if (trash.AlwaysPermanent)
            await trash.DeleteForGoodAsync(landing.Destination, existingPath, false, request.Actor, cancellationToken);
        else
            await trash.MoveInAsync(landing.Destination, existingPath, false, request.Actor, cancellationToken);
        return null;
    }

    /// <summary>The part moved to its place, with the folders on the way: why not, or null once there.</summary>
    private FileOperationResult? MoveIntoPlace(UploadInfo upload, Landing landing, FileActor actor)
    {
        using var hold = scans.TryBeginOperation(landing.Destination);
        if (hold is null)
            return ScanRunning();
        try
        {
            MovePart(upload, landing);
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(
                ex,
                "{Account} could not finish uploading {Name} to {Target}",
                actor.Name,
                upload.Name,
                Display(upload.Target)
            );
            return FileOperations.DiskFailure(ex, $"“{landing.Name}” could not be saved");
        }
    }

    private void MovePart(UploadInfo upload, Landing landing)
    {
        foreach (var made in landing.Created)
            Directory.CreateDirectory(made);
        File.Move(PartPath(upload.Id), landing.Destination, overwrite: false);
        if (upload.Modified is { } modified)
            File.SetLastWriteTimeUtc(landing.Destination, modified.UtcDateTime);
    }

    /// <summary>
    /// Indexed at once (with the folders made on the way), so that it shows as indexed and can be tagged; best effort:
    /// the next scan does it otherwise.
    /// </summary>
    private async Task IndexAsync(string destination, CancellationToken cancellationToken)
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

    /// <summary>The listings that changed told, the upload logged: the file as the library shows it.</summary>
    private FileOperationResult Landed(UploadInfo upload, Landing landing, FileActor actor)
    {
        browser.Invalidate(Path.GetDirectoryName(landing.Destination)!);
        if (landing.Created.Count > 0 && Path.GetDirectoryName(landing.Created[0]) is { } top)
            browser.Invalidate(top);
        var item = browser.ToItem(new FileInfo(landing.Destination))!;
        logger.LogInformation("{Account} uploaded {Path} ({Size} bytes)", actor.Name, item.Path, upload.Size);
        return new FileOperationResult(FileOperationStatus.Done, item);
    }

    /// <summary>What a finish was asked with: the answer to a name taken, who asks, and what they may do.</summary>
    private sealed record FinishRequest(ConflictChoice Conflicts, FileActor Actor, IUploadAccess Access);

    /// <summary>
    /// Where a finished upload goes: its folder (full and relative), its name, and the folders to make on the way.
    /// </summary>
    private sealed record Landing(string Folder, string FolderPath, string Name, List<string> Created)
    {
        public string Destination => Path.Join(Folder, Name);
    }

    private async Task<string?> TooLongForTheIndexAsync(string full, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return db.PathLengthLimit is { } limit && full.Length > limit
            ? $"“{Path.GetFileName(full)}” can't go there: its full path would pass the {limit} characters the index "
                + $"can keep."
            : null;
    }

    private static FileOperationResult ScanRunning() =>
        FileOperationResult.Fail(
            FileOperationStatus.ScanRunning,
            "A scan is running over this folder: try again when it has finished."
        );
}

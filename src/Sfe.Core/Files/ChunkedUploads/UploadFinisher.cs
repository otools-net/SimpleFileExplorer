using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Files.FileChanges;
using Otools.Net.Sfe.Core.Files.Jobs;
using Otools.Net.Sfe.Core.Files.Quotas;
using Otools.Net.Sfe.Core.Files.TrashBin;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Files.ChunkedUploads;

/// <summary>
/// The finish of an upload (<see cref="FinishAsync"/>): the file placed in the library, a name taken answered, the file
/// indexed (<see cref="UploadArrivals"/>).
/// </summary>
public sealed class UploadFinisher(
    IDbContextFactory<SfeDbContext> dbFactory,
    LibraryPaths paths,
    UploadRecords records,
    UploadPlaces places,
    ScanCoordinator scans,
    Trash trash,
    UploadArrivals arrivals,
    SpaceQuotas quotas,
    ILogger<Uploads> logger
)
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
        var gate = records.GateOf(id);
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
        if (records.Find(id) is not { } upload || !File.Exists(records.PartPath(id)))
        {
            return FileOperationResult.Fail(
                FileOperationStatus.NotFound,
                "This upload is not there any more: start it again."
            );
        }

        if (upload.Received != upload.Size || new FileInfo(records.PartPath(id)).Length != upload.Size)
        {
            return FileOperationResult.Fail(
                FileOperationStatus.Invalid,
                $"“{Uploads.Base(upload.Name)}” is not fully uploaded yet."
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
        // Counted in its home folder before its reservation goes, so that it is never in neither.
        quotas.Wrote(landing.Destination, upload.Size);
        records.Remove(upload);
        await arrivals.TryIndexAsync(landing.Destination, cancellationToken);
        return arrivals.Landed(upload, landing.Destination, landing.Created, request.Actor);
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
            folderPath = Uploads.Join(folderPath, segment);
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
                records.Remove(upload);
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
        var existingPath = Uploads.Join(landing.FolderPath, landing.Name);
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
        File.Move(records.PartPath(upload.Id), landing.Destination, overwrite: false);
        if (upload.Modified is { } modified)
            File.SetLastWriteTimeUtc(landing.Destination, modified.UtcDateTime);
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

    private string Display(string relative) => relative.Length == 0 ? paths.RootName : relative;
}

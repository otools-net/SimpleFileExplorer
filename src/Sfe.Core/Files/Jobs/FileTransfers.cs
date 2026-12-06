using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Files.FileChanges;
using Otools.Net.Sfe.Core.Files.TrashBin;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Files.Jobs;

/// <summary>
/// One item of a move or copy job (<see cref="FileJobs"/>, agents/docs/features/move-and-copy.md): found, the person's
/// rights checked, a name clash asked, then moved (<see cref="JobMoves"/>), copied (<see cref="JobCopies"/>) or, for a
/// folder of a name already there, merged item by item.
/// </summary>
public sealed class FileTransfers(
    LibraryPaths paths,
    LibraryClashes clashes,
    IndexPathLength pathLength,
    JobMoves moves,
    JobCopies copies,
    PartialItems partials,
    NewNameChecks names,
    ILogger<FileJobs> logger
)
{
    internal async Task<FileJobItem> ItemAsync(
        JobRun job,
        string path,
        JobTarget target,
        CancellationToken cancellationToken
    )
    {
        var move = job.Request.Kind == FileJobKind.Move;
        if (await SourceAsync(job, path) is not (var source, var sourcePath))
            return new FileJobItem(path, null, FileOperationStatus.NotFound, "It was not found.");
        // Moving takes it away from where it is: a write there too.
        if (move && job.Access.IsReadOnly(source))
        {
            return new FileJobItem(
                path,
                null,
                FileOperationStatus.Forbidden,
                "It is behind a link leaving the library, which is read-only: copy it instead."
            );
        }
        var (name, badName) = NameOf(job, source, target);
        if (badName is not null)
            return new FileJobItem(path, null, FileOperationStatus.Invalid, badName);
        var item = new JobItem(
            path,
            source,
            sourcePath,
            Path.Combine(target.Full, name),
            LibraryClashes.Join(target.Path, name),
            Directory.Exists(source)
        );
        if (await RefusalAsync(job, item, target) is { } refusal)
            return refusal;

        // A name clash: the person's choice, asked when needed.
        var (clash, refused, merge) = await clashes.ClashAsync(job, ClashOf(job, item, target), cancellationToken);
        if (refused is not null)
            return refused;
        item = item with
        {
            Destination = Path.Combine(target.Full, clash!),
            DestinationPath = LibraryClashes.Join(target.Path, clash!),
        };
        if (merge)
        {
            var merged = new MergedFolder(item.Source, item.SourcePath, item.Destination, item.DestinationPath);
            return await MergeAsync(job, path, merged, cancellationToken);
        }
        var growth = item.Destination.Length - item.Source.Length;
        if (await pathLength.TooLongAsync(item.Source, growth, cancellationToken) is { } tooLong)
            return new FileJobItem(path, null, FileOperationStatus.Invalid, tooLong);

        return move
            ? await moves.MoveAsync(job, item, cancellationToken)
            : await copies.CopyAsync(job, item, cancellationToken);
    }

    /// <summary>
    /// The name the item takes in the target: the request's new name for a single item (checked as any new name), else
    /// its own; why the new name can't be used.
    /// </summary>
    private (string Name, string? Refused) NameOf(JobRun job, string source, JobTarget target)
    {
        var own = Path.GetFileName(source);
        if (job.Request is not { NewName: { } wanted, Paths.Count: 1 } || wanted == own)
            return (own, null);
        return names.Check(target.Path, wanted) is { Error: { } error } ? (own, error.Message) : (wanted, null);
    }

    /// <summary>The item the request names (full path, library path), when it is there and may be seen.</summary>
    private async Task<(string Source, string SourcePath)?> SourceAsync(JobRun job, string path)
    {
        if (
            LibraryPaths.NormalizeRelative(path) is not { Length: > 0 }
            || !paths.TryResolve(path, out var source)
            || paths.ToRelative(source) is not { Length: > 0 } sourcePath
            || (!File.Exists(source) && !Directory.Exists(source))
            || job.Access.IsProtected(source)
            || !await job.Access.MayAsync(sourcePath, Rights.Browse)
        )
        {
            return null;
        }
        return (source, sourcePath);
    }

    /// <summary>
    /// Why the item may not go to the target: the person's rights (moves change the source's folder and the target,
    /// copies open the source and change the target), a folder into itself, a move to where it already is.
    /// </summary>
    private static async Task<FileJobItem?> RefusalAsync(JobRun job, JobItem item, JobTarget target)
    {
        var move = job.Request.Kind == FileJobKind.Move;
        var right = move ? Rights.MoveFiles : Rights.CopyFiles;
        var name = Path.GetFileName(item.Source);
        // A copied folder: its files; the folders below that may not be opened are left out.
        var allowed = move
            ? await job.Access.MayAsync(item.SourcePath, right)
                && await job.Access.MayAsync(JobPaths.Parent(item.SourcePath), right)
                && (!item.IsFolder || await job.Access.MayThroughoutAsync(item.SourcePath, right))
            : await job.Access.MayAsync(item.SourcePath, Rights.ViewFiles);
        if (!allowed || !await job.Access.MayAsync(target.Path, right))
        {
            return new FileJobItem(
                item.Path,
                null,
                FileOperationStatus.Forbidden,
                $"You may not {(move ? "move" : "copy")} “{name}” there."
            );
        }

        if (item.IsFolder && FolderPolicy.IsSameOrBelow(target.Path, item.SourcePath))
            return new FileJobItem(item.Path, null, FileOperationStatus.Failed, $"“{name}” can't go into itself.");
        if (move && item.KeepsItsPlace(target))
        {
            var already = $"“{name}” is already there.";
            return new FileJobItem(item.Path, item.SourcePath, FileOperationStatus.Skipped, already);
        }
        return null;
    }

    /// <summary>What the clash check of an item reads: a copy into its own folder keeps both by itself.</summary>
    private static ClashCheck ClashOf(JobRun job, JobItem item, JobTarget target)
    {
        var kind = job.Request.Kind;
        return new ClashCheck
        {
            Path = item.Path,
            Source = item.Source,
            SourcePath = item.SourcePath,
            IsFolder = item.IsFolder,
            TargetPath = target.Path,
            TargetFull = target.Full,
            Name = Path.GetFileName(item.Destination),
            KeepBoth = kind == FileJobKind.Copy && item.KeepsItsPlace(target),
            MergeRight = kind == FileJobKind.Move ? Rights.MoveFiles : Rights.CopyFiles,
        };
    }

    /// <summary>
    /// A folder merged into the folder of its name there: each item it holds moved or copied into it as an item of
    /// the job (rights, clash questions, merged again); then, for a move, the folder goes once nothing is left in it.
    /// One result for the folder, saying what was left out.
    /// </summary>
    private async Task<FileJobItem> MergeAsync(
        JobRun job,
        string path,
        MergedFolder folder,
        CancellationToken cancellationToken
    )
    {
        var move = job.Request.Kind == FileJobKind.Move;
        if (!move)
            partials.RemoveLeftovers(job, folder.Into);
        var tally = new MergeTally(JobPaths.Base(folder.SourcePath), folder.IntoPath);
        // Read first: a move changes what the folder holds.
        var entries = new DirectoryInfo(folder.Source)
            .EnumerateFileSystemInfos("*", new EnumerationOptions { AttributesToSkip = 0, IgnoreInaccessible = true })
            .ToList();
        foreach (var entry in entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var entryPath = LibraryClashes.Join(folder.SourcePath, entry.Name);
            // A copy never follows links (as a copied folder's).
            tally.Add(
                !move && entry.LinkTarget is not null
                    ? new FileJobItem(
                        entryPath,
                        null,
                        FileOperationStatus.Skipped,
                        $"“{entry.Name}” was left out: it is a link."
                    )
                    : await MergeEntryAsync(job, entryPath, folder, cancellationToken)
            );
        }
        if (move)
            await moves.RemoveEmptiedAsync(job, folder);
        logger.LogInformation(
            "{Account} merged {Path} into {Target}",
            job.Actor.Name,
            folder.SourcePath,
            folder.IntoPath
        );
        return tally.Result(path);
    }

    private async Task<FileJobItem> MergeEntryAsync(
        JobRun job,
        string entryPath,
        MergedFolder folder,
        CancellationToken cancellationToken
    )
    {
        try
        {
            return await job.BeginAsync(entryPath)
                ?? await ItemAsync(job, entryPath, new JobTarget(folder.IntoPath, folder.Into), cancellationToken);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(
                ex,
                "{Account} could not merge {Path} into {Target}",
                job.Actor.Name,
                entryPath,
                folder.IntoPath
            );
            return new FileJobItem(
                entryPath,
                null,
                FileOperationStatus.Failed,
                FailureOf(ex, entryPath, job.Request.Kind)
            );
        }
    }

    /// <summary>The reason an item failed for <paramref name="ex"/>, a failure of the disk.</summary>
    internal static string? FailureOf(Exception ex, string path, FileJobKind kind) =>
        ex is LinksInsideException or NoRoomException
            ? ex.Message
            : FileOperations.DiskFailure(ex, $"“{JobPaths.Base(path)}” could not be {Done(kind)}").Message;

    /// <summary>What a job of this kind does to an item, as the end of "could not be …".</summary>
    private static string Done(FileJobKind kind) =>
        kind switch
        {
            FileJobKind.Move => "moved",
            FileJobKind.Copy => "copied",
            _ => "extracted",
        };
}

using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Activity;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Files.DiskAccess;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Files.FileChanges;

/// <summary>
/// New folders and files the web client makes in the library (agents/docs/development/file-management-plan.md), and
/// the answers file changes share; renames are <see cref="FileRenames"/>, deletes <see cref="FileDeletes"/>. Paths are
/// root-relative; the routes have checked the rights and folder rules of the person. New names never replace
/// anything: an existing name, even one the person can't see, answers <see cref="FileOperationStatus.Exists"/>.
/// </summary>
public sealed class FileOperations(
    IDbContextFactory<SfeDbContext> dbFactory,
    LibraryPaths paths,
    LibraryBrowser browser,
    DirectoryIndexer indexer,
    ScanCoordinator scans,
    NewNameChecks names,
    ActivityRecorder activity,
    ILogger<FileOperations> logger
)
{
    /// <summary>Creates the folder <paramref name="name"/> in <paramref name="parent"/>.</summary>
    public async Task<FileOperationResult> CreateFolderAsync(
        string? parent,
        string? name,
        FileActor actor,
        CancellationToken cancellationToken = default
    )
    {
        if (!TryPlaceNew(parent, name, out var item, out var refusal))
            return refusal;

        using var operation = scans.TryBeginOperation(item.Target);
        if (operation is null)
            return ScanRunning();
        try
        {
            Directory.CreateDirectory(item.Target);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(
                ex,
                "{Account} could not create the folder {Name} in {Folder}",
                actor.Name,
                item.Name,
                Display(item.ParentPath)
            );
            return DiskFailure(ex, $"The folder “{item.Name}” could not be created");
        }

        await TryIndexNewFolderAsync(item, cancellationToken);

        browser.Invalidate(item.ParentFull);
        var created = browser.ToItem(new DirectoryInfo(item.Target))!;
        logger.LogInformation("{Account} created the folder {Path}", actor.Name, created.Path);
        activity.Item(ActivityKind.Added, actor, new ActivityItem(item.Target, IsFolder: true));
        return new FileOperationResult(FileOperationStatus.Done, created);
    }

    /// <summary>
    /// Creates the file <paramref name="name"/> in the folder <paramref name="parent"/>, empty or with
    /// <paramref name="content"/> (an editor's "Save a copy"), indexed at once.
    /// </summary>
    public async Task<FileOperationResult> CreateFileAsync(
        string? parent,
        string? name,
        FileActor actor,
        CancellationToken cancellationToken = default,
        byte[]? content = null
    )
    {
        if (!TryPlaceNew(parent, name, out var item, out var refusal))
            return refusal;

        using var operation = scans.TryBeginOperation(item.Target);
        if (operation is null)
            return ScanRunning();
        if (!TryCreateNew(item, actor, out var stream, out var notCreated))
            return notCreated;
        if (await WriteNewAsync(item, stream, content, actor, cancellationToken) is { } notWritten)
            return notWritten;

        await TryIndexNewFileAsync(item, cancellationToken);

        browser.Invalidate(item.ParentFull);
        var created = browser.ToItem(new FileInfo(item.Target))!;
        logger.LogInformation("{Account} created the file {Path}", actor.Name, created.Path);
        activity.Item(ActivityKind.Added, actor, new ActivityItem(item.Target, IsFolder: false));
        return new FileOperationResult(FileOperationStatus.Done, created);
    }

    /// <summary>
    /// The new folder indexed at once where its parent is, so that it isn't shown as "not indexed" until the next scan;
    /// best effort.
    /// </summary>
    private async Task TryIndexNewFolderAsync(NewItem item, CancellationToken cancellationToken)
    {
        try
        {
            await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
            if (await indexer.FolderIdAsync(db, item.ParentFull, create: false, cancellationToken) is not null)
                await indexer.FolderIdAsync(db, item.Target, create: true, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Could not index the new folder {Name}", item.Target);
        }
    }

    /// <summary>The new file indexed at once; best effort (the next scan does it otherwise).</summary>
    private async Task TryIndexNewFileAsync(NewItem item, CancellationToken cancellationToken)
    {
        try
        {
            await indexer.IndexFilesAsync([item.Target], cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Could not index the new file {Name}", item.Target);
        }
    }

    /// <summary>
    /// Where a new file or folder named <paramref name="name"/> goes in <paramref name="parent"/>; refused when the
    /// folder is not there, the name can't be used or is taken.
    /// </summary>
    private bool TryPlaceNew(
        string? parent,
        string? name,
        [NotNullWhen(true)] out NewItem? item,
        [NotNullWhen(false)] out FileOperationResult? refusal
    )
    {
        item = null;
        refusal = null;
        if (
            LibraryPaths.NormalizeRelative(parent) is not { } parentPath
            || !paths.TryResolve(parentPath, out var parentFull)
            || !Directory.Exists(parentFull)
        )
        {
            refusal = FileOperationResult.Fail(FileOperationStatus.NotFound, "The folder was not found.");
            return false;
        }

        if (names.Check(parentPath, name) is { Error: { } error })
        {
            refusal = error;
            return false;
        }

        var target = Path.Join(parentFull, name);
        if (File.Exists(target) || Directory.Exists(target))
        {
            refusal = Exists(name!);
            return false;
        }

        item = new NewItem(parentPath, parentFull, name!, target);
        return true;
    }

    /// <summary>The new file made, never over something that appeared since the check; why not.</summary>
    private bool TryCreateNew(
        NewItem item,
        FileActor actor,
        [NotNullWhen(true)] out FileStream? stream,
        [NotNullWhen(false)] out FileOperationResult? refusal
    )
    {
        stream = null;
        refusal = null;
        try
        {
            stream = new FileStream(
                item.Target,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                64 * 1024,
                useAsync: true
            );
            return true;
        }
        catch (IOException) when (File.Exists(item.Target) || Directory.Exists(item.Target))
        {
            refusal = Exists(item.Name);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(
                ex,
                "{Account} could not create the file {Name} in {Folder}",
                actor.Name,
                item.Name,
                Display(item.ParentPath)
            );
            refusal = DiskFailure(ex, $"The file “{item.Name}” could not be created");
        }
        return false;
    }

    /// <summary>
    /// The content written into the new file and the file closed: why not (the half-written file deleted), or null.
    /// </summary>
    private async Task<FileOperationResult?> WriteNewAsync(
        NewItem item,
        FileStream stream,
        byte[]? content,
        FileActor actor,
        CancellationToken cancellationToken
    )
    {
        try
        {
            await WriteAndCloseAsync(stream, content, cancellationToken);
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OperationCanceledException)
        {
            // Half a file is no copy: what was made goes.
            TryDeleteHalfWritten(item.Target);
            if (ex is OperationCanceledException)
                throw;
            logger.LogWarning(
                ex,
                "{Account} could not write the file {Name} in {Folder}",
                actor.Name,
                item.Name,
                Display(item.ParentPath)
            );
            return DiskFailure(ex, $"The file “{item.Name}” could not be written");
        }
    }

    private static async Task WriteAndCloseAsync(
        FileStream stream,
        byte[]? content,
        CancellationToken cancellationToken
    )
    {
        await using (stream)
        {
            if (content is { Length: > 0 })
                await stream.WriteAsync(content, cancellationToken);
        }
    }

    private void TryDeleteHalfWritten(string target)
    {
        try
        {
            File.Delete(target);
        }
        catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(cleanup, "Could not delete the half-written file {Name}", target);
        }
    }

    /// <summary>A new file or folder: its folder (relative and full), its name, its full path.</summary>
    private sealed record NewItem(string ParentPath, string ParentFull, string Name, string Target);

    internal static FileOperationResult Exists(string name) =>
        FileOperationResult.Fail(FileOperationStatus.Exists, $"There is already a file or folder named “{name}” here.");

    internal static FileOperationResult ScanRunning() =>
        FileOperationResult.Fail(
            FileOperationStatus.ScanRunning,
            "A scan is running over this folder: try again when it has finished."
        );

    /// <summary>The disk refused: said without the server's paths (the exception's message has them).</summary>
    internal static FileOperationResult DiskFailure(Exception ex, string what) =>
        FileOperationResult.Fail(
            FileOperationStatus.Failed,
            ex switch
            {
                UnauthorizedAccessException refused => $"{what}: {DiskRefusals.Reason(refused)}",
                IOException io when IsInUse(io) =>
                    $"{what}: it is in use, by another program or a video playing. Close it and try again.",
                // Windows answers "access denied" when a folder holds an open file, as when the account may not write.
                IOException { HResult: AccessDenied } =>
                    $"{what}: a file in it is in use (another program, a video playing), "
                        + $"or the server's account may not change files there.",
                _ => $"{what}: the disk refused it.",
            }
        );

    private const int AccessDenied = unchecked((int)0x80070005);

    /// <summary>A sharing or lock violation (Windows): another program has the file open.</summary>
    internal static bool IsInUse(IOException ex) => (ex.HResult & 0xFFFF) is 32 or 33;

    private string Display(string relative) => relative.Length == 0 ? paths.RootName : relative;
}

using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Files;

/// <summary>New folders and files: the place checked, the folder or file made, indexed at once.</summary>
public sealed partial class FileOperations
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

        // Indexed at once where its parent is, so that it isn't shown as "not indexed" until the next scan.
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

        browser.Invalidate(item.ParentFull);
        var created = browser.ToItem(new DirectoryInfo(item.Target))!;
        logger.LogInformation("{Account} created the folder {Path}", actor.Name, created.Path);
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

        try
        {
            await indexer.IndexFilesAsync([item.Target], cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Could not index the new file {Name}", item.Target);
        }

        browser.Invalidate(item.ParentFull);
        var created = browser.ToItem(new FileInfo(item.Target))!;
        logger.LogInformation("{Account} created the file {Path}", actor.Name, created.Path);
        return new FileOperationResult(FileOperationStatus.Done, created);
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

        if (Target(parentPath, name) is { Error: { } error })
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
}

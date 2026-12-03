using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Logging;

namespace Otools.Net.Sfe.Core.Files.TextFiles;

/// <summary>
/// Saving over a file: the version checked, the previous version kept in the trash, the new content swapped in whole.
/// </summary>
public sealed partial class FileContent
{
    /// <summary>
    /// Saves <paramref name="content"/> over the file <paramref name="relative"/>, as a text editor of the OS does, but
    /// safely: only over the version the <paramref name="request"/> names (<c>*</c>: whatever is there), the previous
    /// version kept in the trash once per editing session (unless the request says not to: a space that deletes for
    /// good), the new content written beside it and swapped in whole (never half a file), its index row and the
    /// listings refreshed. The file keeps its tags, attributes and permissions.
    /// </summary>
    public Task<OverwriteResult> OverwriteAsync(
        string relative,
        byte[] content,
        OverwriteRequest request,
        CancellationToken cancellationToken = default
    ) => OverwriteAsync(relative, new MemoryStream(content, writable: false), request, cancellationToken);

    /// <summary>
    /// The same with what is written read from <paramref name="content"/> (from its start): the picture editor's
    /// spooled file, never a whole picture in memory.
    /// </summary>
    public async Task<OverwriteResult> OverwriteAsync(
        string relative,
        Stream content,
        OverwriteRequest request,
        CancellationToken cancellationToken = default
    )
    {
        var (ifMatch, session, keepPrevious, actor) = request;
        if (!TryResolveFile(relative, out var file))
            return new OverwriteResult(OverwriteStatus.NotFound, Message: "The file is not there any more.");
        if (Unwritable(new FileInfo(file.Full)) is { } refused)
            return refused;

        await _writing.WaitAsync(cancellationToken);
        try
        {
            using var operation = scans.TryBeginOperation(file.Full);
            if (operation is null)
            {
                return new OverwriteResult(
                    OverwriteStatus.ScanRunning,
                    Message: "A scan is running over this folder: save again when it has finished."
                );
            }

            if (await ChangedSinceAsync(file.Full, ifMatch, cancellationToken) is { } changed)
                return changed;
            ForgetOldSessions();
            var key = (actor.AccountId, session, file.Canonical.ToLowerInvariant());
            int? trashId = null;
            if (keepPrevious && !_kept.ContainsKey(key))
            {
                var (keptId, notKept) = await KeepPreviousAsync(file, actor, cancellationToken);
                if (notKept is not null)
                    return notKept;
                trashId = keptId;
            }

            if (await WriteOverAsync(file, content, trashId, actor, cancellationToken) is { } failed)
                return failed;
            if (keepPrevious)
                _kept[key] = DateTime.UtcNow;
            // Saved: what follows can't undo it.
            return await SavedAsync(file, trashId, actor, cancellationToken);
        }
        finally
        {
            _writing.Release();
        }
    }

    /// <summary>The new content in place of the old, at once (retried while the file is in use).</summary>
    internal static async Task ReplaceAsync(string temporary, string full)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                // Windows keeps the file's creation time, attributes and permissions; elsewhere a rename over it.
                File.Replace(temporary, full, destinationBackupFileName: null, ignoreMetadataErrors: true);
                return;
            }
            catch (IOException) when (attempt < InUseAttempts && File.Exists(temporary))
            {
                await Task.Delay(InUseDelay);
            }
        }
    }

    private async Task ForgetPreviousAsync(int trashId)
    {
        try
        {
            await purge.PurgeAsync(trashId, null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Could not take back the previous version kept in the trash ({Id})", trashId);
        }
    }

    private void ForgetOldSessions()
    {
        var limit = DateTime.UtcNow - SessionLifetime;
        foreach (var (key, since) in _kept)
        {
            if (since < limit)
                _kept.TryRemove(key, out _);
        }
    }

    private void TryDelete(string file)
    {
        try
        {
            if (File.Exists(file))
                File.Delete(file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Could not delete the temporary file {File}", file);
        }
    }

    /// <summary>The library's file at <paramref name="relative"/>, with its path as the library writes it.</summary>
    private bool TryResolveFile(string relative, [NotNullWhen(true)] out SavedFile? file)
    {
        file = null;
        if (!paths.TryResolve(relative, out var full) || paths.ToRelative(full) is not { Length: > 0 } canonical)
            return false;
        if (!File.Exists(full))
            return false;
        file = new SavedFile(full, canonical);
        return true;
    }

    /// <summary>Why the file can't be saved over: a link, or marked read-only.</summary>
    private static OverwriteResult? Unwritable(FileInfo info)
    {
        if (info.LinkTarget is not null)
        {
            return new OverwriteResult(
                OverwriteStatus.IsLink,
                Message: "This file is a link to another one: it can't be saved here. Save a copy instead."
            );
        }

        if (!info.IsReadOnly)
            return null;
        return new OverwriteResult(
            OverwriteStatus.ReadOnly,
            Message: "This file is marked read-only on the server: it can't be saved over. Save a copy instead."
        );
    }

    /// <summary>The file's version when it is not <paramref name="ifMatch"/> (<c>*</c>: never).</summary>
    private static async Task<OverwriteResult?> ChangedSinceAsync(
        string full,
        string ifMatch,
        CancellationToken cancellationToken
    )
    {
        if (ifMatch == "*")
            return null;
        var current = await FileVersion.OfFileAsync(full, cancellationToken);
        if (current.Token == ifMatch)
            return null;
        return new OverwriteResult(
            OverwriteStatus.Changed,
            current,
            Message: "The file was changed elsewhere since it was opened."
        );
    }

    /// <summary>The previous version copied into the trash: its entry, or why the save stops.</summary>
    private async Task<(int? TrashId, OverwriteResult? NotKept)> KeepPreviousAsync(
        SavedFile file,
        FileActor actor,
        CancellationToken cancellationToken
    )
    {
        try
        {
            return (await trash.CopyInAsync(file.Full, file.Canonical, actor, cancellationToken), null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(
                ex,
                "{Account} could not save {Path}: its previous version could not be kept in the trash",
                actor.Name,
                file.Canonical
            );
            return (
                null,
                new OverwriteResult(
                    OverwriteStatus.Failed,
                    Message: "The file was not saved: its previous version could not be kept in the trash."
                )
            );
        }
    }

    /// <summary>
    /// The new content written beside the file and swapped in: why not (nothing left behind, the previous version
    /// taken back from the trash), or null once saved.
    /// </summary>
    private async Task<OverwriteResult?> WriteOverAsync(
        SavedFile file,
        Stream content,
        int? trashId,
        FileActor actor,
        CancellationToken cancellationToken
    )
    {
        var temporary = Path.Combine(
            Path.GetDirectoryName(file.Full)!,
            $".{Path.GetFileName(file.Full)}.{Guid.NewGuid():N}.sfe-tmp"
        );
        try
        {
            await WriteAndSwapAsync(temporary, file.Full, content, cancellationToken);
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            TryDelete(temporary);
            if (trashId is { } id)
                await ForgetPreviousAsync(id);
            logger.LogWarning(ex, "{Account} could not save {Path}", actor.Name, file.Canonical);
            return new OverwriteResult(
                OverwriteStatus.Failed,
                Message: ex is UnauthorizedAccessException
                    ? "The file was not saved: the server may not write it."
                    : "The file was not saved: it is in use, or the disk refused. Try again in a moment."
            );
        }
    }

    /// <summary>The content written to <paramref name="temporary"/>, flushed to the disk, then put in place.</summary>
    private static async Task WriteAndSwapAsync(
        string temporary,
        string full,
        Stream content,
        CancellationToken cancellationToken
    )
    {
        await using (
            var stream = new FileStream(
                temporary,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                64 * 1024,
                useAsync: true
            )
        )
        {
            content.Position = 0;
            await content.CopyToAsync(stream, cancellationToken);
            await stream.FlushAsync(cancellationToken);
            stream.Flush(flushToDisk: true);
        }
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(temporary, File.GetUnixFileMode(full));
        await ReplaceAsync(temporary, full);
    }

    /// <summary>The index row and the listings told of the new content (best effort): the version saved.</summary>
    private async Task<OverwriteResult> SavedAsync(
        SavedFile file,
        int? trashId,
        FileActor actor,
        CancellationToken cancellationToken
    )
    {
        await TryRefreshIndexAsync(file);
        browser.Invalidate(Path.GetDirectoryName(file.Full)!);
        logger.LogInformation("{Account} saved {Path}", actor.Name, file.Canonical);
        // Read back from the disk: the same token as one computed from the bytes, without holding them.
        var version = await FileVersion.OfFileAsync(file.Full, cancellationToken);
        return new OverwriteResult(OverwriteStatus.Done, version, trashId);
    }

    /// <summary>The index row takes the new content; best effort (the next scan does it otherwise).</summary>
    private async Task TryRefreshIndexAsync(SavedFile file)
    {
        try
        {
            // Saved: what follows can't undo it, so it no longer stops when the person leaves.
            await indexer.RefreshFileAsync(file.Full, CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "The index could not take the new content of {Path}: the next scan does",
                file.Canonical
            );
        }
    }

    /// <summary>A file being saved over: its full path and its path in the library.</summary>
    private sealed record SavedFile(string Full, string Canonical);
}

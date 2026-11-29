using System.Security.Cryptography;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Connections.FileServers;

/// <summary>
/// Uploads written on the file server as they come: a partial file in the target's folder
/// (<c>name.1a2b3c4d.sfe-partial</c>, whose path is the upload's session) takes each part at its offset, then is
/// renamed to the name placed at the finish and given the uploader's date. An upload given up leaves its partial file
/// (as on Google Drive).
/// </summary>
internal sealed class FileServerUploads(FileServerTree tree, FileServerWrites writes)
{
    /// <summary>Makes the partial file, and the folders missing on the way; its path names the upload.</summary>
    public async Task<string> BeginAsync(string path, CancellationToken cancellationToken)
    {
        var folder = RemotePaths.Parent(path);
        await writes.EnsureFolderAsync(folder, cancellationToken);
        var mark = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(4));
        var partial = RemotePaths.Combine(folder, $"{RemotePaths.NameOf(path)}.{mark}{LibraryPaths.PartialSuffix}");
        var session = await tree.SessionAsync(cancellationToken);
        await (await session.OpenWriteAsync(tree.Full(partial), 0, cancellationToken)).DisposeAsync();
        return partial;
    }

    /// <summary>
    /// Writes a part at <paramref name="offset"/>; <see cref="RemoteErrorKind.WrongOffset"/> (with the bytes the
    /// partial file holds) when it doesn't end there.
    /// </summary>
    public async Task AppendAsync(string upload, long offset, Stream part, CancellationToken cancellationToken)
    {
        var held = await LengthAsync(upload, cancellationToken);
        if (held != offset)
        {
            throw new RemoteStorageException(RemoteErrorKind.WrongOffset, $"The upload is at {held}.")
            {
                Offset = held,
            };
        }
        var session = await tree.SessionAsync(cancellationToken);
        await using var file = await session.OpenWriteAsync(tree.Full(upload), offset, cancellationToken);
        await part.CopyToAsync(file, cancellationToken);
    }

    /// <summary>Names the partial file holding all of the file as <paramref name="target"/> says.</summary>
    public async Task<RemoteItem> FinishAsync(
        string upload,
        RemoteUploadTarget target,
        CancellationToken cancellationToken
    )
    {
        if (await LengthAsync(upload, cancellationToken) != target.Length)
            throw new RemoteStorageException(RemoteErrorKind.Refused, "The upload does not hold all of the file yet.");
        await writes.EnsureFolderAsync(RemotePaths.Parent(target.Path), cancellationToken);
        var (path, replace) = await writes.PlaceAsync(target.Path, target.Conflict, false, cancellationToken);
        await writes.RenameAsync(upload, path, replace, cancellationToken);
        if (target.Modified is { } modified)
            await DateAsync(path, modified.UtcDateTime, cancellationToken);
        return await tree.ItemAsync(path, cancellationToken);
    }

    /// <summary>The bytes an upload's partial file holds; <see cref="RemoteErrorKind.NotFound"/> for none.</summary>
    private async Task<long> LengthAsync(string upload, CancellationToken cancellationToken)
    {
        var isUpload = RemotePaths.Normalize(upload) == upload && LibraryPaths.IsPartial(upload);
        if (!isUpload || await tree.EntryAsync(upload, cancellationToken) is not { IsFolder: false } entry)
            throw new RemoteStorageException(RemoteErrorKind.NotFound, "No such upload.");
        return entry.Length ?? 0;
    }

    /// <summary>The uploader's date, when the server takes it: the file is made either way.</summary>
    private async Task DateAsync(string path, DateTime modified, CancellationToken cancellationToken)
    {
        var session = await tree.SessionAsync(cancellationToken);
        try
        {
            await session.SetModifiedAsync(tree.Full(path), modified, cancellationToken);
        }
        catch (RemoteStorageException error)
            when (error.Kind is RemoteErrorKind.Refused or RemoteErrorKind.NotSupported)
        {
            // Some servers keep their own dates: the upload's time it is.
        }
    }
}

namespace Otools.Net.Sfe.Core.Connections.FileServers;

/// <summary>
/// The files of a file server speaking a protocol of paths (SFTP, FTP) seen from a connection's root folder, over
/// one <see cref="IFileServerSession"/> opened at the first call: a folder listed whole, a file read from an offset
/// (ranges), uploads written on the server as they come (<see cref="FileServerUploads"/>), new folders, moves and
/// renames, deletes for good (<see cref="FileServerWrites"/>). No copies (the protocols have none), thumbnails, change
/// cursor or content hash (agents/docs/features/sftp.md).
/// </summary>
public sealed class FileServerStorage : IRemoteStorage
{
    private readonly FileServerTree _tree;
    private readonly FileServerWrites _writes;
    private readonly FileServerUploads _uploads;

    /// <param name="connect">Opens the session, signed in: called once, at the first call.</param>
    /// <param name="top">The server's folder the connection was made on (absolute): paths are below it and
    /// <paramref name="rootPath"/>.</param>
    /// <param name="rootPath">The connection's root folder, below <paramref name="top"/>.</param>
    /// <param name="serverName">How messages name the server: "SFTP server".</param>
    public FileServerStorage(
        Func<CancellationToken, Task<IFileServerSession>> connect,
        string top,
        string rootPath,
        string serverName
    )
    {
        _tree = new FileServerTree(connect, top, rootPath, serverName);
        _writes = new FileServerWrites(_tree);
        _uploads = new FileServerUploads(_tree, _writes);
    }

    /// <inheritdoc/>
    public async Task<RemotePage> ListAsync(string path, string? cursor, CancellationToken cancellationToken)
    {
        if (await _tree.EntryAsync(path, cancellationToken) is not { IsFolder: true })
            throw new RemoteStorageException(RemoteErrorKind.NotFound, $"No such folder on the {_tree.ServerName}.");
        var session = await _tree.SessionAsync(cancellationToken);
        var entries = await session.ListAsync(_tree.Full(path), cancellationToken);
        var items = entries.Select(e => FileServerTree.ItemOf(RemotePaths.Combine(path, e.Name), e));
        return new RemotePage([.. items], null);
    }

    /// <inheritdoc/>
    public async Task<RemoteItem?> GetAsync(string path, CancellationToken cancellationToken) =>
        await _tree.EntryAsync(path, cancellationToken) is { } entry ? FileServerTree.ItemOf(path, entry) : null;

    /// <inheritdoc/>
    public async Task<RemoteContent> OpenReadAsync(string path, RemoteRange? range, CancellationToken cancellationToken)
    {
        if (await _tree.EntryAsync(path, cancellationToken) is not { IsFolder: false } entry)
            throw _tree.Missing();
        var total = entry.Length;
        var from = range?.From ?? 0;
        if (from > 0 && from >= total)
        {
            throw new RemoteStorageException(
                RemoteErrorKind.Refused,
                "The part asked for starts after the file's end."
            );
        }

        var session = await _tree.SessionAsync(cancellationToken);
        var stream = await session.OpenReadAsync(_tree.Full(path), from, cancellationToken);
        if (range is null)
            return new RemoteContent(stream, total, total);

        var last = total - 1;
        if (range.To is { } to)
            last = last is { } end ? Math.Min(to, end) : to;
        var length = last - from + 1;
        var served = length is { } bytes ? new RangeStream(stream, bytes) : stream;
        return new RemoteContent(served, length, total, new RemoteRange(from, last));
    }

    /// <inheritdoc/>
    public Task<string> BeginUploadAsync(string path, long length, CancellationToken cancellationToken) =>
        _uploads.BeginAsync(path, cancellationToken);

    /// <inheritdoc/>
    public Task AppendUploadAsync(string upload, long offset, Stream part, CancellationToken cancellationToken) =>
        _uploads.AppendAsync(upload, offset, part, cancellationToken);

    /// <inheritdoc/>
    public Task<RemoteItem> FinishUploadAsync(
        string upload,
        RemoteUploadTarget target,
        CancellationToken cancellationToken
    ) => _uploads.FinishAsync(upload, target, cancellationToken);

    /// <inheritdoc/>
    public Task<RemoteItem> CreateFolderAsync(string path, CancellationToken cancellationToken) =>
        _writes.CreateFolderAsync(path, cancellationToken);

    /// <inheritdoc/>
    public Task<RemoteItem> MoveAsync(
        string from,
        string to,
        RemoteConflict conflict,
        CancellationToken cancellationToken
    ) =>
        from.Length == 0
            ? throw new RemoteStorageException(RemoteErrorKind.NotFound, "The connection's top can't be moved.")
            : _writes.MoveAsync(from, to, conflict, cancellationToken);

    /// <inheritdoc/>
    public Task<RemoteItem> CopyAsync(
        string from,
        string to,
        RemoteConflict conflict,
        CancellationToken cancellationToken
    ) =>
        throw new RemoteStorageException(RemoteErrorKind.NotSupported, $"An {_tree.ServerName} copies nothing itself.");

    /// <inheritdoc/>
    public Task DeleteAsync(string path, CancellationToken cancellationToken) =>
        path.Length == 0
            ? throw new RemoteStorageException(RemoteErrorKind.Refused, "The connection's top can't be deleted.")
            : _writes.DeleteAsync(path, cancellationToken);

    /// <inheritdoc/>
    public Task<RemoteContent?> ThumbnailAsync(string path, int size, CancellationToken cancellationToken) =>
        throw new RemoteStorageException(RemoteErrorKind.NotSupported, $"An {_tree.ServerName} makes no thumbnails.");

    /// <inheritdoc/>
    public Task<RemoteChanges> ChangesAsync(string? cursor, CancellationToken cancellationToken) =>
        throw new RemoteStorageException(RemoteErrorKind.NotSupported, $"An {_tree.ServerName} tells no changes.");

    /// <summary>The space of the disk holding the connection's top, when the server tells it.</summary>
    public async Task<RemoteSpace?> SpaceAsync(CancellationToken cancellationToken)
    {
        var session = await _tree.SessionAsync(cancellationToken);
        return await session.SpaceAsync(_tree.Full(""), cancellationToken);
    }

    /// <inheritdoc/>
    public ValueTask DisposeAsync() => _tree.DisposeAsync();
}

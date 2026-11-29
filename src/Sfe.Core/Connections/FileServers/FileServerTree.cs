namespace Otools.Net.Sfe.Core.Connections.FileServers;

/// <summary>
/// A connection's folder on a file server: its session (opened at the first call, once), where a path of the
/// connection is on the server (<see cref="Full"/>), and its items as <see cref="RemoteItem"/>s. Shared by
/// <see cref="FileServerStorage"/>, <see cref="FileServerWrites"/> and <see cref="FileServerUploads"/>.
/// </summary>
internal sealed class FileServerTree(
    Func<CancellationToken, Task<IFileServerSession>> connect,
    string top,
    string rootPath,
    string serverName
) : IAsyncDisposable
{
    private readonly SemaphoreSlim _opening = new(1, 1);
    private IFileServerSession? _session;

    /// <summary>How messages name the server: "SFTP server".</summary>
    public string ServerName { get; } = serverName;

    /// <summary>The session, opened by the first call.</summary>
    public async Task<IFileServerSession> SessionAsync(CancellationToken cancellationToken)
    {
        if (_session is { } open)
            return open;
        await _opening.WaitAsync(cancellationToken);
        try
        {
            return _session ??= await connect(cancellationToken);
        }
        finally
        {
            _opening.Release();
        }
    }

    /// <summary>
    /// The server's path of a path of the connection: below the folder signed in to (<paramref name="top"/>) and the
    /// connection's root folder.
    /// </summary>
    public string Full(string path)
    {
        var relative = RemotePaths.Combine(rootPath, path);
        if (relative.Length == 0)
            return top;
        return top.EndsWith('/') ? top + relative : $"{top}/{relative}";
    }

    /// <summary>The item at a path of the connection; null when nothing is there.</summary>
    public async Task<FileServerEntry?> EntryAsync(string path, CancellationToken cancellationToken)
    {
        var session = await SessionAsync(cancellationToken);
        return await session.GetAsync(Full(path), cancellationToken);
    }

    /// <summary>The item at a path of the connection; <see cref="RemoteErrorKind.NotFound"/> when nothing is there.
    /// </summary>
    public async Task<RemoteItem> ItemAsync(string path, CancellationToken cancellationToken) =>
        await EntryAsync(path, cancellationToken) is { } entry ? ItemOf(path, entry) : throw Missing();

    public static RemoteItem ItemOf(string path, FileServerEntry entry) =>
        new(
            path.Length == 0 ? "" : RemotePaths.NameOf(path),
            path,
            entry.IsFolder,
            entry.IsFolder ? null : entry.Length,
            entry.Modified
        );

    public RemoteStorageException Missing() =>
        new(RemoteErrorKind.NotFound, $"No such file or folder on the {ServerName}.");

    public async ValueTask DisposeAsync()
    {
        if (_session is not null)
            await _session.DisposeAsync();
        _opening.Dispose();
    }
}

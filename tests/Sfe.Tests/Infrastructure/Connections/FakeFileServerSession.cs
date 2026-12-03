using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Connections.FileServers;

namespace Otools.Net.Sfe.Tests.Infrastructure.Connections;

/// <summary>
/// One connection to a <see cref="FakeFileServer"/> (<see cref="FakeSftp"/> makes one per connect): its files are the
/// server's, its own <see cref="IsOpen"/> ends when disposed or when the server drops it on cue
/// (<see cref="FakeFileServer.DropBefore"/>, <see cref="FakeFileServer.DropAfter"/>,
/// <see cref="FakeFileServer.DropReadAfter"/>), as a connection lost in the middle of an operation.
/// </summary>
public sealed class FakeFileServerSession(FakeFileServer server) : IFileServerSession
{
    public string Home => server.Home;

    public bool IsOpen { get; private set; } = true;

    public Task<IReadOnlyList<FileServerEntry>> ListAsync(string folder, CancellationToken cancellationToken) =>
        RunAsync("list", () => server.ListAsync(folder, cancellationToken));

    public Task<FileServerEntry?> GetAsync(string path, CancellationToken cancellationToken) =>
        RunAsync("get", () => server.GetAsync(path, cancellationToken));

    public async Task<Stream> OpenReadAsync(string path, long offset, CancellationToken cancellationToken)
    {
        var stream = await RunAsync("read", () => server.OpenReadAsync(path, offset, cancellationToken));
        return server.TakeReadDrop() is { } bytes ? new DroppingStream(this, stream, bytes) : stream;
    }

    public Task<Stream> OpenWriteAsync(string path, long offset, CancellationToken cancellationToken) =>
        RunAsync("write", () => server.OpenWriteAsync(path, offset, cancellationToken));

    public Task CreateFolderAsync(string path, CancellationToken cancellationToken) =>
        RunAsync("mkdir", () => Done(server.CreateFolderAsync(path, cancellationToken)));

    public Task RenameAsync(string from, string to, CancellationToken cancellationToken) =>
        RunAsync("rename", () => Done(server.RenameAsync(from, to, cancellationToken)));

    public Task DeleteFileAsync(string path, CancellationToken cancellationToken) =>
        RunAsync("rm", () => Done(server.DeleteFileAsync(path, cancellationToken)));

    public Task DeleteFolderAsync(string path, CancellationToken cancellationToken) =>
        RunAsync("rmdir", () => Done(server.DeleteFolderAsync(path, cancellationToken)));

    public Task SetModifiedAsync(string path, DateTime modified, CancellationToken cancellationToken) =>
        RunAsync("date", () => Done(server.SetModifiedAsync(path, modified, cancellationToken)));

    public Task<RemoteSpace?> SpaceAsync(string path, CancellationToken cancellationToken) =>
        RunAsync("space", () => server.SpaceAsync(path, cancellationToken));

    public async ValueTask DisposeAsync()
    {
        IsOpen = false;
        await server.DisposeAsync();
    }

    /// <summary>The connection is lost: what is asked of it fails from now on.</summary>
    public void Drop() => IsOpen = false;

    private async Task<T> RunAsync<T>(string call, Func<Task<T>> operation)
    {
        if (!IsOpen)
            throw Lost();
        if (server.TakeDrop(call, after: false))
        {
            Drop();
            throw Lost();
        }
        var result = await operation();
        if (server.TakeDrop(call, after: true))
        {
            Drop();
            throw Lost();
        }
        return result;
    }

    private static async Task<bool> Done(Task operation)
    {
        await operation;
        return true;
    }

    private static RemoteStorageException Lost() =>
        new(RemoteErrorKind.Unavailable, "The SFTP server can't be reached, or it closed the connection.");

    /// <summary>Serves some bytes, then loses the connection.</summary>
    private sealed class DroppingStream(FakeFileServerSession session, Stream inner, long served) : MemoryStream
    {
        private long _left = served;

        public override async ValueTask<int> ReadAsync(
            Memory<byte> buffer,
            CancellationToken cancellationToken = default
        )
        {
            if (_left <= 0 || !session.IsOpen)
            {
                session.Drop();
                throw Lost();
            }
            var read = await inner.ReadAsync(buffer[..(int)Math.Min(buffer.Length, _left)], cancellationToken);
            _left -= read;
            return read;
        }
    }
}

namespace Otools.Net.Sfe.Core.Connections.FileServers;

/// <summary>
/// The session <see cref="FileServerStorage"/> uses: each operation borrows one from the pool and gives it back (a
/// stream keeps it until disposed). When the connection is lost during an operation (the session no longer
/// <see cref="IFileServerSession.IsOpen">open</see>), the session is closed, a new one opened, and the operation tried
/// once more: a change first checks whether the lost try was done (a folder there, a name moved, an item gone), so
/// nothing is done twice. A read goes on from where it stopped (<see cref="ResumingReadStream"/>); a write stream
/// can't, and the upload's next part finds where the file stands (<see cref="RemoteErrorKind.WrongOffset"/>).
/// </summary>
internal sealed class RecoveringSession(
    FileServerSessionPool pool,
    FileServerAccount account,
    Func<CancellationToken, Task<IFileServerSession>> connect
) : IFileServerSession
{
    /// <summary>Asked of a session lent for it.</summary>
    public string Home => throw new NotSupportedException("A connection's top is kept with its credentials.");

    public bool IsOpen => true;

    public Task<IReadOnlyList<FileServerEntry>> ListAsync(string folder, CancellationToken cancellationToken) =>
        RunAsync(s => s.ListAsync(folder, cancellationToken), null, cancellationToken);

    public Task<FileServerEntry?> GetAsync(string path, CancellationToken cancellationToken) =>
        RunAsync(s => s.GetAsync(path, cancellationToken), null, cancellationToken);

    public async Task<Stream> OpenReadAsync(string path, long offset, CancellationToken cancellationToken)
    {
        var (lease, stream) = await OpenAsync(s => s.OpenReadAsync(path, offset, cancellationToken), cancellationToken);
        return new ResumingReadStream(this, path, offset, lease, stream);
    }

    public async Task<Stream> OpenWriteAsync(string path, long offset, CancellationToken cancellationToken)
    {
        var (lease, stream) = await OpenAsync(
            s => s.OpenWriteAsync(path, offset, cancellationToken),
            cancellationToken
        );
        return new LeasedStream(lease, stream);
    }

    public Task CreateFolderAsync(string path, CancellationToken cancellationToken) =>
        RunAsync(
            s => DoneAsync(s.CreateFolderAsync(path, cancellationToken)),
            async s => await s.GetAsync(path, cancellationToken) is { IsFolder: true },
            cancellationToken
        );

    public Task RenameAsync(string from, string to, CancellationToken cancellationToken) =>
        RunAsync(
            s => DoneAsync(s.RenameAsync(from, to, cancellationToken)),
            async s =>
                await s.GetAsync(from, cancellationToken) is null
                && await s.GetAsync(to, cancellationToken) is not null,
            cancellationToken
        );

    public Task DeleteFileAsync(string path, CancellationToken cancellationToken) =>
        RunAsync(
            s => DoneAsync(s.DeleteFileAsync(path, cancellationToken)),
            async s => await s.GetAsync(path, cancellationToken) is null,
            cancellationToken
        );

    public Task DeleteFolderAsync(string path, CancellationToken cancellationToken) =>
        RunAsync(
            s => DoneAsync(s.DeleteFolderAsync(path, cancellationToken)),
            async s => await s.GetAsync(path, cancellationToken) is null,
            cancellationToken
        );

    public Task SetModifiedAsync(string path, DateTime modified, CancellationToken cancellationToken) =>
        RunAsync(s => DoneAsync(s.SetModifiedAsync(path, modified, cancellationToken)), null, cancellationToken);

    public Task<RemoteSpace?> SpaceAsync(string path, CancellationToken cancellationToken) =>
        RunAsync(s => s.SpaceAsync(path, cancellationToken), null, cancellationToken);

    /// <summary>Nothing to close: every lease is given back by its operation or stream.</summary>
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    /// <summary>
    /// A lent session and what <paramref name="open"/> made with it, kept lent; tried again on a new session when
    /// the connection was lost.
    /// </summary>
    internal async Task<(FileServerLease Lease, Stream Stream)> OpenAsync(
        Func<IFileServerSession, Task<Stream>> open,
        CancellationToken cancellationToken
    )
    {
        for (var attempt = 1; ; attempt++)
        {
            var lease = await pool.LeaseAsync(account, connect, cancellationToken);
            try
            {
                return (lease, await open(lease.Session));
            }
            catch (Exception error)
            {
                var lost = GiveBack(lease, error);
                if (!lost || attempt == 2)
                    throw;
            }
        }
    }

    /// <summary>
    /// Runs one operation on a lent session; when the connection was lost, once more on a new one, unless
    /// <paramref name="done"/> finds the lost try was done.
    /// </summary>
    private async Task<T> RunAsync<T>(
        Func<IFileServerSession, Task<T>> operation,
        Func<IFileServerSession, Task<bool>>? done,
        CancellationToken cancellationToken
    )
    {
        for (var attempt = 1; ; attempt++)
        {
            var lease = await pool.LeaseAsync(account, connect, cancellationToken);
            try
            {
                var result =
                    attempt > 1 && done is not null && await done(lease.Session)
                        ? default!
                        : await operation(lease.Session);
                lease.Dispose();
                return result;
            }
            catch (Exception error)
            {
                var lost = GiveBack(lease, error);
                if (!lost || attempt == 2)
                    throw;
            }
        }
    }

    /// <summary>
    /// Gives a lease back after a failure: broken when the connection was lost or the server gave no answer in time
    /// (the session is in doubt); true when the operation may be tried again on a new session.
    /// </summary>
    internal static bool GiveBack(FileServerLease lease, Exception error)
    {
        var lost = !lease.Session.IsOpen && error is not OperationCanceledException;
        var doubtful = error is RemoteStorageException { Kind: RemoteErrorKind.Unavailable };
        if (lost || doubtful)
            lease.ReturnBroken();
        else
            lease.Dispose();
        return lost;
    }

    private static async Task<bool> DoneAsync(Task operation)
    {
        await operation;
        return true;
    }
}

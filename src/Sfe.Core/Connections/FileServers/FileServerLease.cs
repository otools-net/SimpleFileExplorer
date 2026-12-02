namespace Otools.Net.Sfe.Core.Connections.FileServers;

/// <summary>
/// A session lent by <see cref="FileServerSessionPool"/> for one operation (or one stream): given back once, sound or
/// <see cref="ReturnBroken">broken</see>.
/// </summary>
public sealed class FileServerLease : IDisposable
{
    private readonly FileServerSessionPool _pool;
    private readonly PooledSession _pooled;
    private int _returned;

    internal FileServerLease(FileServerSessionPool pool, PooledSession pooled)
    {
        _pool = pool;
        _pooled = pooled;
    }

    /// <summary>The session lent.</summary>
    public IFileServerSession Session => _pooled.Session!;

    /// <summary>Gives the session back to be lent again.</summary>
    public void Dispose() => Return(broken: false);

    /// <summary>Gives the session back to be closed: an operation on it failed leaving it in doubt.</summary>
    public void ReturnBroken() => Return(broken: true);

    private void Return(bool broken)
    {
        if (Interlocked.Exchange(ref _returned, 1) == 0)
            _pool.Return(_pooled, broken);
    }
}

using Otools.Net.Sfe.Core.Connections.Outbound;

namespace Otools.Net.Sfe.Core.Connections.FileServers;

/// <summary>
/// The sessions open to file servers, lent for an operation and kept for the next one: servers limit the sessions of
/// an account, and opening one (a connection, a sign-in) costs more than most operations. A session is lent again
/// only for the credentials it was opened with; one may serve <c>operationsPerSession</c> operations at once (SFTP
/// runs many over one connection; FTP one). At most <see cref="FileServerAccount.MaxSessions"/> are open to an account:
/// an idle one of other credentials is closed to make room, else the operation waits (up to
/// <see cref="WaitLimit"/>). Sessions unused for <see cref="IdleLimit"/>, closed by the server or left in doubt by an
/// operation are closed (agents/docs/features/sftp.md).
/// </summary>
public sealed class FileServerSessionPool : IAsyncDisposable
{
    /// <summary>How long a session unused stays open.</summary>
    public static readonly TimeSpan IdleLimit = TimeSpan.FromMinutes(2);

    /// <summary>How long an operation waits for a session when the account's are all busy, by default.</summary>
    public static readonly TimeSpan WaitLimit = OutboundPolicy.AnswerTimeout;

    private readonly object _lock = new();
    private readonly Dictionary<string, List<PooledSession>> _accounts = new(StringComparer.Ordinal);
    private readonly int _operationsPerSession;
    private readonly TimeProvider _clock;
    private readonly TimeSpan _waitLimit;
    private readonly ITimer _sweep;
    private TaskCompletionSource _changed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private bool _disposed;

    /// <param name="operationsPerSession">Operations one session serves at once.</param>
    /// <param name="clock">Tells the time of idle sessions (the system's by default).</param>
    /// <param name="waitLimit">How long an operation waits for a session (<see cref="WaitLimit"/> by default).</param>
    public FileServerSessionPool(int operationsPerSession, TimeProvider? clock = null, TimeSpan? waitLimit = null)
    {
        _waitLimit = waitLimit ?? WaitLimit;
        _operationsPerSession = operationsPerSession;
        _clock = clock ?? TimeProvider.System;
        _sweep = _clock.CreateTimer(_ => CloseIdle(), null, IdleLimit / 2, IdleLimit / 2);
    }

    /// <summary>Sessions open now (or being opened) to an account.</summary>
    public int OpenTo(string account)
    {
        lock (_lock)
            return _accounts.GetValueOrDefault(account)?.Count ?? 0;
    }

    /// <summary>
    /// A session for <paramref name="account"/>: one open with the same credentials, else a new one made by
    /// <paramref name="connect"/>, else one freed within <see cref="WaitLimit"/>
    /// (<see cref="RemoteErrorKind.Unavailable"/> after).
    /// </summary>
    public async Task<FileServerLease> LeaseAsync(
        FileServerAccount account,
        Func<CancellationToken, Task<IFileServerSession>> connect,
        CancellationToken cancellationToken
    )
    {
        using var waiting = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        waiting.CancelAfter(_waitLimit);
        while (true)
        {
            var (lease, opening, changed) = TryLend(account);
            if (lease is not null)
                return lease;
            if (opening is not null)
                return await OpenAsync(account, opening, connect, cancellationToken);
            await WaitAsync(changed!, waiting.Token, cancellationToken);
        }
    }

    /// <summary>Closes the sessions unused for <see cref="IdleLimit"/> and those closed or broken.</summary>
    public void CloseIdle()
    {
        var limit = _clock.GetUtcNow() - IdleLimit;
        List<PooledSession> closing = [];
        lock (_lock)
        {
            foreach (var (account, sessions) in _accounts.ToList())
            {
                closing.AddRange(
                    TakeAll(sessions, p => p.IsSpent || p.Session is not null && p.Active == 0 && p.LastUsed <= limit)
                );
                if (sessions.Count == 0)
                    _accounts.Remove(account);
            }
        }
        Close(closing);
        Signal();
    }

    /// <summary>Closes every session; later operations are refused.</summary>
    public async ValueTask DisposeAsync()
    {
        await _sweep.DisposeAsync();
        List<PooledSession> closing;
        lock (_lock)
        {
            _disposed = true;
            closing = [.. _accounts.Values.SelectMany(s => s).Where(p => p.Session is not null)];
            _accounts.Clear();
        }
        Close(closing);
        Signal();
    }

    /// <summary>A session given back by its lease.</summary>
    internal void Return(PooledSession pooled, bool broken)
    {
        List<PooledSession> closing = [];
        lock (_lock)
        {
            pooled.Active--;
            pooled.LastUsed = _clock.GetUtcNow();
            pooled.Broken |= broken;
            if (pooled.IsSpent)
            {
                closing.Add(pooled);
                RemoveFromAccounts(pooled);
            }
        }
        Close(closing);
        Signal();
    }

    /// <summary>
    /// Under the lock: a lease of a session open, or a place kept for a new one, or what to wait for.
    /// </summary>
    private (FileServerLease? Lease, PooledSession? Opening, Task? Changed) TryLend(FileServerAccount account)
    {
        List<PooledSession> closing = [];
        try
        {
            lock (_lock)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                if (!_accounts.TryGetValue(account.Account, out var sessions))
                    _accounts[account.Account] = sessions = [];
                closing.AddRange(TakeAll(sessions, p => p.IsSpent));
                if (sessions.FirstOrDefault(p => p.CanLend(account.Key, _operationsPerSession)) is { } open)
                {
                    open.Active++;
                    return (new FileServerLease(this, open), null, null);
                }
                if (sessions.Count >= account.MaxSessions)
                    closing.AddRange(TakeAll(sessions, p => p.Session is not null && p.Active == 0, 1));
                if (sessions.Count >= account.MaxSessions)
                    return (null, null, _changed.Task);
                var opening = new PooledSession(account.Key) { Active = 1 };
                sessions.Add(opening);
                return (null, opening, null);
            }
        }
        finally
        {
            Close(closing);
        }
    }

    private async Task<FileServerLease> OpenAsync(
        FileServerAccount account,
        PooledSession opening,
        Func<CancellationToken, Task<IFileServerSession>> connect,
        CancellationToken cancellationToken
    )
    {
        IFileServerSession session;
        try
        {
            session = await connect(cancellationToken);
        }
        catch
        {
            lock (_lock)
                _accounts.GetValueOrDefault(account.Account)?.Remove(opening);
            Signal();
            throw;
        }
        lock (_lock)
        {
            opening.Session = session;
            opening.LastUsed = _clock.GetUtcNow();
        }
        return new FileServerLease(this, opening);
    }

    private static async Task WaitAsync(Task changed, CancellationToken waiting, CancellationToken cancellationToken)
    {
        try
        {
            await changed.WaitAsync(waiting);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new RemoteStorageException(
                RemoteErrorKind.Unavailable,
                "All of the server's sessions are busy: try again in a moment."
            );
        }
    }

    /// <summary>Wakes the operations waiting for a session.</summary>
    private void Signal()
    {
        TaskCompletionSource changed;
        lock (_lock)
        {
            changed = _changed;
            _changed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        }
        changed.TrySetResult();
    }

    private void RemoveFromAccounts(PooledSession pooled)
    {
        foreach (var sessions in _accounts.Values)
            sessions.Remove(pooled);
    }

    private static List<PooledSession> TakeAll(
        List<PooledSession> sessions,
        Func<PooledSession, bool> which,
        int most = int.MaxValue
    )
    {
        var taken = sessions.Where(which).Take(most).ToList();
        foreach (var pooled in taken)
            sessions.Remove(pooled);
        return taken;
    }

    /// <summary>Closes sessions taken out of the pool, out of its lock; a close failing is no matter.</summary>
    private static void Close(List<PooledSession> closing)
    {
        foreach (var pooled in closing)
            _ = CloseAsync(pooled.Session!);
    }

    private static async Task CloseAsync(IFileServerSession session)
    {
        try
        {
            await session.DisposeAsync();
        }
        catch (Exception error) when (error is RemoteStorageException or IOException or ObjectDisposedException)
        {
            // Already gone.
        }
    }
}

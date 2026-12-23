using System.Collections.Concurrent;

namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// The network drive's write locks (RFC 4918 class 2; agents/docs/features/webdav-server.md, §4), in memory, per
/// space: a restart forgets them and clients lock again. They bind WebDAV requests only; the web app and its jobs
/// ignore them. Expired locks are dropped when a call meets them, and all of them by a sweep at most once a minute
/// (run by the next call), so memory never holds more than the caps.
/// </summary>
public sealed class DavLocks(TimeProvider time)
{
    /// <summary>How often expired locks are swept.</summary>
    public static readonly TimeSpan SweepEvery = TimeSpan.FromMinutes(1);

    private readonly ConcurrentDictionary<int, DavSpaceLocks> _spaces = new();
    private long _nextSweep;

    /// <summary>How many locks may be held (the tests lower them).</summary>
    public DavLockCaps Caps { get; set; } = DavLockCaps.Usual;

    /// <summary>Now, as the locks count time.</summary>
    public DateTimeOffset Now => time.GetUtcNow();

    /// <summary>
    /// Takes <paramref name="candidate"/> in <paramref name="space"/> unless it conflicts or a cap is full.
    /// </summary>
    public DavLockTaking Take(int space, DavLock candidate) => Of(space).Take(candidate, Caps, Swept());

    /// <summary>
    /// The locks holding <paramref name="path"/>: its own, and those of everything below a folder above.
    /// </summary>
    public IReadOnlyList<DavLock> Covering(int space, string path) => Of(space).Covering(path, Swept());

    /// <summary>The locks of items below <paramref name="path"/>.</summary>
    public IReadOnlyList<DavLock> Below(int space, string path) => Of(space).Below(path, Swept());

    /// <summary>The lock of <paramref name="token"/>, while it lasts.</summary>
    public DavLock? Find(int space, string token) => Of(space).Find(token, Swept());

    /// <summary>The lock of <paramref name="token"/> made to last <paramref name="timeout"/> from now.</summary>
    public DavLock? Refresh(int space, string token, TimeSpan timeout) => Of(space).Refresh(token, timeout, Swept());

    /// <summary>Removes the lock of <paramref name="token"/>; false when there is none.</summary>
    public bool Remove(int space, string token) => Of(space).Remove(token);

    /// <summary>Removes the locks of <paramref name="path"/> and below it: the item is gone from there.</summary>
    public void ForgetAt(int space, string path)
    {
        if (_spaces.TryGetValue(space, out var locks))
            locks.ForgetAt(path);
    }

    /// <summary>How many locks <paramref name="space"/> holds now.</summary>
    public int CountIn(int space)
    {
        var now = Swept();
        return _spaces.TryGetValue(space, out var locks) ? locks.Sweep(now) : 0;
    }

    /// <summary>
    /// Drops every expired lock now. A space's table stays when it is empty: spaces are few, and a table removed
    /// while a request adds a lock to it would lose that lock.
    /// </summary>
    public void Sweep()
    {
        var now = time.GetUtcNow();
        foreach (var locks in _spaces.Values)
            locks.Sweep(now);
    }

    private DavSpaceLocks Of(int space) => _spaces.GetOrAdd(space, _ => new DavSpaceLocks());

    /// <summary>Now, after a sweep when the last one is a minute old.</summary>
    private DateTimeOffset Swept()
    {
        var now = time.GetUtcNow();
        var next = Interlocked.Read(ref _nextSweep);
        if (now.UtcTicks < next)
            return now;
        // One caller sweeps: the one that moves the next sweep's time.
        if (Interlocked.CompareExchange(ref _nextSweep, (now + SweepEvery).UtcTicks, next) == next)
            Sweep();
        return now;
    }
}

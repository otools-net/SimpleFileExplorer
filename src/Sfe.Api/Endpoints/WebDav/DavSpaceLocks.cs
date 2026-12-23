namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// The WebDAV locks of one space (<see cref="DavLocks"/>), by token and by path. Every call holds the space's own
/// gate; an expired lock is dropped when a call meets it.
/// </summary>
internal sealed class DavSpaceLocks
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, DavLock> _byToken = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<DavLock>> _byPath = new(DavLockPaths.Comparer);
    private readonly Dictionary<int, int> _perAccount = [];

    /// <summary>How many locks the space holds (expired ones not yet dropped included).</summary>
    public int Count
    {
        get
        {
            lock (_gate)
                return _byToken.Count;
        }
    }

    /// <summary>
    /// Takes <paramref name="candidate"/> unless a lock there conflicts with it (an exclusive one, or any when it is
    /// exclusive) or a cap is reached.
    /// </summary>
    public DavLockTaking Take(DavLock candidate, DavLockCaps caps, DateTimeOffset now)
    {
        lock (_gate)
        {
            var scope = candidate.Scope;
            var met = CoveringLocked(scope.Path, now);
            if (scope.Infinite)
                met = [.. met, .. BelowLocked(scope.Path, now)];
            if (met.Any(other => other.Scope.Exclusive || scope.Exclusive))
                return DavLockTaking.Conflict;
            if (_byToken.Count >= caps.PerSpace)
                return DavLockTaking.SpaceFull;
            if (_perAccount.GetValueOrDefault(candidate.Holder.Account) >= caps.PerAccount)
                return DavLockTaking.AccountFull;
            Add(candidate);
            return DavLockTaking.Taken;
        }
    }

    /// <summary>
    /// The locks that hold <paramref name="path"/>: its own, and those of everything below a folder above.
    /// </summary>
    public IReadOnlyList<DavLock> Covering(string path, DateTimeOffset now)
    {
        lock (_gate)
            return CoveringLocked(path, now);
    }

    /// <summary>
    /// The locks of items below <paramref name="path"/> (a folder deleted or moved whole meets them).
    /// </summary>
    public IReadOnlyList<DavLock> Below(string path, DateTimeOffset now)
    {
        lock (_gate)
            return BelowLocked(path, now);
    }

    /// <summary>The lock of <paramref name="token"/>, while it lasts.</summary>
    public DavLock? Find(string token, DateTimeOffset now)
    {
        lock (_gate)
            return Alive(token, now);
    }

    /// <summary>The lock of <paramref name="token"/> made to last <paramref name="timeout"/> from now.</summary>
    public DavLock? Refresh(string token, TimeSpan timeout, DateTimeOffset now)
    {
        lock (_gate)
        {
            if (Alive(token, now) is not { } found)
                return null;
            var refreshed = found with { Timeout = timeout, Expires = now + timeout };
            Remove(found);
            Add(refreshed);
            return refreshed;
        }
    }

    /// <summary>Removes the lock of <paramref name="token"/>; false when there is none.</summary>
    public bool Remove(string token)
    {
        lock (_gate)
        {
            if (!_byToken.TryGetValue(token, out var found))
                return false;
            Remove(found);
            return true;
        }
    }

    /// <summary>
    /// Removes the locks of <paramref name="path"/> and below it: the item is gone (deleted, or moved away; a lock
    /// stays with its address, RFC 4918 §7.7).
    /// </summary>
    public void ForgetAt(string path)
    {
        lock (_gate)
        {
            var gone = _byToken.Values.Where(l => DavLockPaths.Comparer.Equals(l.Path, path) || IsBelow(l, path));
            foreach (var found in gone.ToList())
                Remove(found);
        }
    }

    /// <summary>Drops the expired locks; gives how many are left.</summary>
    public int Sweep(DateTimeOffset now)
    {
        lock (_gate)
        {
            foreach (var expired in _byToken.Values.Where(l => l.Expires <= now).ToList())
                Remove(expired);
            return _byToken.Count;
        }
    }

    private List<DavLock> CoveringLocked(string path, DateTimeOffset now)
    {
        var found = Living(_byPath.GetValueOrDefault(path), now);
        foreach (var folder in DavLockPaths.Above(path))
            found.AddRange(Living(_byPath.GetValueOrDefault(folder), now).Where(l => l.Scope.Infinite));
        return found;
    }

    /// <summary>Every lock below the path: as many steps as the space holds locks, which the caps bound.</summary>
    private List<DavLock> BelowLocked(string path, DateTimeOffset now) =>
        Living([.. _byToken.Values.Where(l => IsBelow(l, path))], now);

    private static bool IsBelow(DavLock found, string path) => DavLockPaths.IsBelow(found.Path, path);

    /// <summary>The locks of <paramref name="locks"/> that still last; the others removed.</summary>
    private List<DavLock> Living(List<DavLock>? locks, DateTimeOffset now)
    {
        if (locks is null)
            return [];
        foreach (var expired in locks.Where(l => l.Expires <= now).ToList())
            Remove(expired);
        return [.. locks.Where(l => l.Expires > now)];
    }

    private DavLock? Alive(string token, DateTimeOffset now)
    {
        if (!_byToken.TryGetValue(token, out var found))
            return null;
        if (found.Expires > now)
            return found;
        Remove(found);
        return null;
    }

    private void Add(DavLock added)
    {
        _byToken[added.Token] = added;
        if (!_byPath.TryGetValue(added.Path, out var atPath))
            _byPath[added.Path] = atPath = [];
        atPath.Add(added);
        _perAccount[added.Holder.Account] = _perAccount.GetValueOrDefault(added.Holder.Account) + 1;
    }

    private void Remove(DavLock removed)
    {
        _byToken.Remove(removed.Token);
        if (_byPath.TryGetValue(removed.Path, out var atPath))
        {
            atPath.RemoveAll(l => l.Token == removed.Token);
            if (atPath.Count == 0)
                _byPath.Remove(removed.Path);
        }
        var held = _perAccount.GetValueOrDefault(removed.Holder.Account) - 1;
        if (held > 0)
            _perAccount[removed.Holder.Account] = held;
        else
            _perAccount.Remove(removed.Holder.Account);
    }
}

using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Files.Quotas;

namespace Otools.Net.Sfe.Core.Access.Quotas;

/// <summary>
/// One space's accounts as the storage limits keep them in memory (<see cref="StorageQuotas"/>): read from the
/// accounts' database again when accounts change, and told of writes and changed folders between counts.
/// </summary>
internal sealed class QuotaLedger
{
    private readonly Lock _lock = new();
    private Dictionary<int, QuotaAccount> _accounts = [];
    private long _counts;

    /// <summary>The <see cref="AccessChanges.Version"/> it was read at; -1 before the first read.</summary>
    public long Version { get; private set; } = -1;

    /// <summary>When it was read.</summary>
    public DateTimeOffset ReadAt { get; private set; }

    /// <summary>
    /// How many counts came in so far: taken before the accounts are read, so that <see cref="Load"/> knows which
    /// counts the database may not have had yet.
    /// </summary>
    public long CountsDone
    {
        get
        {
            lock (_lock)
                return _counts;
        }
    }

    /// <summary>
    /// Takes what was read, keeping what was written and waits to be counted for the accounts still there. A count that
    /// came in after <paramref name="countsBefore"/> (<see cref="CountsDone"/> when the reading began) is kept: the
    /// database may have been read before it was stored there, and its writes are already taken off
    /// <see cref="QuotaAccount.Added"/>.
    /// </summary>
    public void Load(IEnumerable<QuotaAccount> accounts, long version, long countsBefore, DateTimeOffset now)
    {
        lock (_lock)
        {
            var next = accounts.ToDictionary(a => a.UserId);
            foreach (var (id, account) in next)
            {
                if (!_accounts.TryGetValue(id, out var before) || !SameHome(before.Home, account.Home))
                    continue;
                account.Added = before.Added;
                account.DirtySince = before.DirtySince;
                account.LastChange = before.LastChange;
                account.OnlyIfGone = before.OnlyIfGone;
                if (before.CountNumber > countsBefore)
                    KeepCount(account, before);
            }
            _accounts = next;
            Version = version;
            ReadAt = now;
        }
    }

    /// <summary>Read again before the next use (accounts, home folders or limits changed).</summary>
    public void Invalidate()
    {
        lock (_lock)
            Version = -1;
    }

    /// <summary>The accounts with a limit whose home folder holds <paramref name="path"/>.</summary>
    public List<QuotaRoom> LimitsAt(string path)
    {
        lock (_lock)
        {
            return _accounts
                .Values.Where(a => a is { LimitBytes: not null, Home: not null })
                .Where(a => FolderPolicy.IsSameOrBelow(path, a.Home!))
                .Select(a => new QuotaRoom(a.UserId, a.Home!, a.LimitBytes!.Value, a.UsedBytes))
                .ToList();
        }
    }

    /// <summary>
    /// <paramref name="bytes"/> written at <paramref name="path"/>: added to the home folders holding it.
    /// </summary>
    public void Wrote(string path, long bytes)
    {
        lock (_lock)
        {
            var holding = _accounts.Values.Where(a => a.Home is { } home && FolderPolicy.IsSameOrBelow(path, home));
            foreach (var account in holding)
                account.Added += bytes;
        }
    }

    /// <summary>
    /// The folder <paramref name="folder"/> changed: the home folders holding it are counted again after a quiet
    /// moment; those below it only if they went away.
    /// </summary>
    public void Changed(string folder, DateTimeOffset now)
    {
        lock (_lock)
        {
            foreach (var account in _accounts.Values.Where(a => a.Home is not null))
            {
                var inside = FolderPolicy.IsSameOrBelow(folder, account.Home!);
                if (!inside && !FolderPolicy.IsSameOrBelow(account.Home!, folder))
                    continue;
                account.OnlyIfGone = account.DirtySince is null ? !inside : account.OnlyIfGone && !inside;
                account.DirtySince ??= now;
                account.LastChange = now;
            }
        }
    }

    /// <summary>Every home folder counted again (an administrator asked, or a scan ended over them).</summary>
    public void CountAll(string? under, DateTimeOffset now)
    {
        lock (_lock)
        {
            foreach (var account in _accounts.Values.Where(a => a.Home is not null))
            {
                if (under is not null && !Overlap(under, account.Home!))
                    continue;
                account.OnlyIfGone = false;
                account.DirtySince ??= now;
                account.LastChange = now - TimeSpan.FromDays(1);
            }
        }
    }

    /// <summary>
    /// The home folders whose count is due at <paramref name="now"/>, taken off the waiting list: what SFE wrote there
    /// so far goes with each, to be taken off once the count is in.
    /// </summary>
    public List<QuotaCount> Due(DateTimeOffset now, QuotaTimings timings)
    {
        lock (_lock)
        {
            var due = new List<QuotaCount>();
            foreach (var account in _accounts.Values.Where(a => a.Home is not null))
            {
                var waited =
                    account.DirtySince is { } since
                    && (now - account.LastChange >= timings.Quiet || now - since >= timings.MaxWait);
                if (!waited && !account.NeedsCount)
                    continue;
                due.Add(
                    new QuotaCount(
                        account.UserId,
                        account.Home!,
                        account.Added,
                        !account.NeedsCount && account.OnlyIfGone
                    )
                );
                account.DirtySince = null;
                account.OnlyIfGone = false;
            }
            return due;
        }
    }

    /// <summary>
    /// The count of <paramref name="count"/> is in: <paramref name="bytes"/>, at <paramref name="at"/>.
    /// </summary>
    public void Counted(QuotaCount count, long bytes, DateTime at)
    {
        lock (_lock)
        {
            if (!_accounts.TryGetValue(count.UserId, out var account) || !SameHome(account.Home, count.Home))
                return;
            account.CountedBytes = bytes;
            account.CountedPath = count.Home;
            account.CountedAt = at;
            account.Added -= count.Added;
            account.CountNumber = ++_counts;
        }
    }

    private static void KeepCount(QuotaAccount account, QuotaAccount before)
    {
        account.CountedBytes = before.CountedBytes;
        account.CountedPath = before.CountedPath;
        account.CountedAt = before.CountedAt;
        account.CountNumber = before.CountNumber;
    }

    /// <summary>The accounts as they are now.</summary>
    public List<QuotaView> Views()
    {
        lock (_lock)
        {
            return _accounts
                .Values.Select(a => new QuotaView(
                    a.UserId,
                    a.UserName,
                    a.DisplayName,
                    a.Home,
                    SameHome(a.CountedPath, a.Home) && a.CountedBytes is not null ? a.UsedBytes : null,
                    a.LimitBytes,
                    a.OwnLimitMegabytes,
                    a.CountedAt
                ))
                .OrderBy(v => v.UserName, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
    }

    private static bool Overlap(string a, string b) =>
        FolderPolicy.IsSameOrBelow(a, b) || FolderPolicy.IsSameOrBelow(b, a);

    private static bool SameHome(string? a, string? b) =>
        a is null ? b is null : b is not null && Paths.LibraryPaths.PathComparer.Equals(a, b);
}

using System.Collections.Concurrent;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Core.Options.Accounts;

namespace Otools.Net.Sfe.Api.Security.SignInSteps;

/// <summary>
/// Failed sign-ins counted per account name and address (<see cref="SecurityOptions.MaxFailedSignIns"/>): after too
/// many, that address waits <see cref="SecurityOptions.LockoutMinutes"/> before trying that name again, while the
/// account's owner signs in from anywhere else. Names that don't exist count the same, so the answers don't tell which
/// exist. The account itself is locked much later (<see cref="SecurityOptions.AccountLockoutFailures"/>, in the
/// database), against guesses from many addresses. Kept in memory: a restart forgets it, as the rate limits.
/// </summary>
public sealed class SignInThrottle(IOptionsMonitor<SecurityOptions> security)
{
    /// <summary>
    /// Entries kept at most; beyond, the expired ones go first, then the oldest tenth (a flood of names must not fill
    /// memory).
    /// </summary>
    public const int MaxEntries = 50_000;

    /// <summary>One entry in this many is dropped when the store is full of entries still counting.</summary>
    private const int DroppedShare = 10;

    private readonly ConcurrentDictionary<(string Name, string Address), Entry> _entries = new();

    private sealed class Entry
    {
        public int Failures;
        public DateTimeOffset LastFailure;
        public DateTimeOffset? LockedUntil;
    }

    private TimeSpan Lockout => TimeSpan.FromMinutes(Math.Max(1, security.CurrentValue.LockoutMinutes));

    /// <summary>When the address may try the name again; null when it may now.</summary>
    public DateTimeOffset? LockedUntil(string? name, string address) =>
        _entries.TryGetValue(Key(name, address), out var entry)
        && entry.LockedUntil is { } until
        && until > DateTimeOffset.UtcNow
            ? until
            : null;

    /// <summary>Whether failures of the address for the name are being counted (or it is locked out).</summary>
    public bool IsCounting(string? name, string address) =>
        _entries.TryGetValue(Key(name, address), out var entry)
        && (entry.LockedUntil > DateTimeOffset.UtcNow || DateTimeOffset.UtcNow - entry.LastFailure <= Lockout);

    /// <summary>
    /// Counts a failure; answers when the address may try again if it is now locked out: after
    /// <see cref="SecurityOptions.MaxFailedSignIns"/> failures, times <paramref name="factor"/>.
    /// </summary>
    public DateTimeOffset? Failed(string? name, string address, int factor = 1)
    {
        var max = security.CurrentValue.MaxFailedSignIns * Math.Max(1, factor);
        if (max <= 0)
            return null;
        if (_entries.Count >= MaxEntries)
            Trim();

        var now = DateTimeOffset.UtcNow;
        var entry = _entries.GetOrAdd(Key(name, address), _ => new Entry());
        lock (entry)
        {
            // Failures older than a lockout are forgotten.
            if (now - entry.LastFailure > Lockout)
                entry.Failures = 0;
            entry.Failures++;
            entry.LastFailure = now;
            if (entry.Failures < max)
                return null;
            entry.Failures = 0;
            entry.LockedUntil = now + Lockout;
            return entry.LockedUntil;
        }
    }

    /// <summary>
    /// Forgets the failures of <paramref name="name"/> from <paramref name="address"/>: its password was right.
    /// </summary>
    public void Succeeded(string? name, string address) => _entries.TryRemove(Key(name, address), out _);

    private void Trim()
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var (key, entry) in _entries)
        {
            if (!(entry.LockedUntil > now) && now - entry.LastFailure > Lockout)
                _entries.TryRemove(key, out _);
        }

        if (_entries.Count >= MaxEntries)
            DropOldest();
    }

    /// <summary>
    /// A flood of names or addresses makes room by losing its own oldest entries, those waiting out a lockout last:
    /// clearing everything would let it reset the counters of every other guesser.
    /// </summary>
    private void DropOldest()
    {
        var now = DateTimeOffset.UtcNow;
        var oldest = _entries
            .OrderBy(pair => pair.Value.LockedUntil > now)
            .ThenBy(pair => pair.Value.LastFailure)
            .Take(MaxEntries / DroppedShare)
            .Select(pair => pair.Key)
            .ToList();
        foreach (var key in oldest)
            _entries.TryRemove(key, out _);
    }

    private static (string, string) Key(string? name, string address) =>
        ((name ?? string.Empty).Trim().ToUpperInvariant(), address);
}

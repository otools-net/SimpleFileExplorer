using Otools.Net.Sfe.Core.Library;

namespace Otools.Net.Sfe.Core.Timeline;

/// <summary>
/// The counts of <see cref="TimelineService"/> kept a short while, as the tags' are (<c>TagFileCounts</c>): counting a
/// scope reads every picture and video in it, and a timeline asks again each time it opens. Dropped when SFE changes a
/// folder of the library (<see cref="LibraryBrowser.Changes"/>); scans, the photo details task and tags changed show
/// after <see cref="Lifetime"/>.
/// </summary>
public sealed class TimelineCounts(LibraryBrowser browser)
{
    /// <summary>How long counts are reused.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(60);

    /// <summary>Counts kept at most (scopes, searches, folder rules and days); all dropped when full.</summary>
    private const int MaxEntries = 64;

    private sealed record Entry(object Value, long Changes, DateTime LoadedAt);

    private readonly Dictionary<string, Entry> _entries = [];
    private readonly Lock _gate = new();

    /// <summary>The value kept under <paramref name="key"/>, else what <paramref name="count"/> reads, kept.</summary>
    public async Task<T> GetAsync<T>(string key, Func<Task<T>> count)
        where T : class
    {
        var changes = browser.Changes;
        lock (_gate)
        {
            if (_entries.TryGetValue(key, out var kept) && IsFresh(kept, changes) && kept.Value is T value)
                return value;
        }

        var counted = await count();
        lock (_gate)
        {
            if (_entries.Count >= MaxEntries)
                _entries.Clear();
            _entries[key] = new Entry(counted, changes, DateTime.UtcNow);
        }
        return counted;
    }

    private static bool IsFresh(Entry entry, long changes) =>
        entry.Changes == changes && DateTime.UtcNow - entry.LoadedAt < Lifetime;
}

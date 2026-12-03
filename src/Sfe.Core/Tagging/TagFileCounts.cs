using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Tagging;

/// <summary>The number of files of each tag, kept a short while for <see cref="TagService"/>.</summary>
public sealed class TagFileCounts(LibraryPaths paths)
{
    /// <summary>
    /// How long file counts per tag are reused: removing files from the index (scan) changes them too.
    /// </summary>
    private static readonly TimeSpan FileCountLifetime = TimeSpan.FromSeconds(30);

    private sealed record FileCounts(Dictionary<int, int> Counts, long Version, DateTime LoadedAt);

    /// <summary>
    /// Counts kept for subjects that folder rules restrict, by <see cref="PathFilter.Key"/>; all dropped when full.
    /// </summary>
    private const int CachedFilteredCounts = 64;

    private FileCounts? _fileCounts;
    private readonly Dictionary<string, FileCounts> _filteredCounts = [];
    private readonly Lock _filteredCountsGate = new();
    private long _fileCountsVersion;

    /// <summary>
    /// Number of files per tag. Counting reads every file-tag link, and the tag picker asks for counts as the user
    /// types, so they are kept a short while and dropped when this service changes links. With a
    /// <paramref name="visible"/> filter (folder rules) only those files count, kept per filter.
    /// </summary>
    public async Task<Dictionary<int, int>> GetAsync(
        SfeDbContext db,
        CancellationToken cancellationToken,
        PathFilter? visible = null
    )
    {
        var version = Interlocked.Read(ref _fileCountsVersion);
        if (visible is null || visible.IsEverything)
        {
            if (
                _fileCounts is { } cached
                && cached.Version == version
                && DateTime.UtcNow - cached.LoadedAt < FileCountLifetime
            )
            {
                return cached.Counts;
            }

            var counts = await db
                .FileTags.GroupBy(l => l.TagId)
                .Select(g => new { TagId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(g => g.TagId, g => g.Count, cancellationToken);
            _fileCounts = new FileCounts(counts, version, DateTime.UtcNow);
            return counts;
        }

        lock (_filteredCountsGate)
        {
            if (
                _filteredCounts.TryGetValue(visible.Key, out var cached)
                && cached.Version == version
                && DateTime.UtcNow - cached.LoadedAt < FileCountLifetime
            )
            {
                return cached.Counts;
            }
        }

        var filtered = await db
            .Files.AsNoTracking()
            .WhereVisible(db, visible, f => f.FullName, paths)
            .SelectMany(f => f.TagLinks)
            .GroupBy(l => l.TagId)
            .Select(g => new { TagId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.TagId, g => g.Count, cancellationToken);
        lock (_filteredCountsGate)
        {
            if (_filteredCounts.Count >= CachedFilteredCounts)
                _filteredCounts.Clear();
            _filteredCounts[visible.Key] = new FileCounts(filtered, version, DateTime.UtcNow);
        }
        return filtered;
    }

    /// <summary>Drops the cached counts: file-tag links changed.</summary>
    public void Invalidate() => Interlocked.Increment(ref _fileCountsVersion);
}

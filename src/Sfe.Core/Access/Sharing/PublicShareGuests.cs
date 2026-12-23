using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Access.Sharing;

/// <summary>
/// The shares as their guests' routes read and count them (agents/docs/features/public-shares.md, §3 and §4): found by
/// their token when opened, then by id, kept in memory at most <see cref="CacheLife"/> and read again as soon as an
/// owner or administrator changes any share (<see cref="AccessChanges"/>). Opens are written at most once a minute per
/// share; downloads are counted in the database, so that the limit holds across requests and servers' restarts.
/// </summary>
public sealed class PublicShareGuests(
    IDbContextFactory<AccessDbContext> dbFactory,
    AccessChanges changes,
    TimeProvider clock
)
{
    /// <summary>How long a share read by id is kept before it is read again.</summary>
    public static readonly TimeSpan CacheLife = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Shares kept at most; past it, the cache starts again (only shares opened with a pass are kept).
    /// </summary>
    private const int MaxCached = 4096;

    /// <summary>How often a share's opens are written at most.</summary>
    private static readonly TimeSpan OpenWrites = TimeSpan.FromMinutes(1);

    private readonly ConcurrentDictionary<long, (long Version, DateTime Read, GuestShare? Share)> _cache = new();
    private readonly ConcurrentDictionary<long, OpenCounter> _opens = new();

    private sealed class OpenCounter
    {
        public int Pending;
        public DateTime Written = DateTime.MinValue;
    }

    /// <summary>
    /// The share whose token is <paramref name="lookup"/> and a secret of hash <paramref name="hash"/>; null when no
    /// share has that token. An unknown lookup costs the same comparison as a known one.
    /// </summary>
    public async Task<GuestShare?> FindByTokenAsync(string lookup, byte[] hash, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var row = await db.PublicShares.AsNoTracking().FirstOrDefaultAsync(s => s.Lookup == lookup, cancellationToken);
        var matches = PublicShareToken.Matches(hash, row?.SecretHash ?? PublicShareToken.NoHash);
        return row is not null && matches ? await ReadAsync(db, row, cancellationToken) : null;
    }

    /// <summary>The share of id <paramref name="id"/>, ended or not; null when there is none.</summary>
    public async Task<GuestShare?> FindAsync(long id, CancellationToken cancellationToken)
    {
        var version = changes.Version;
        var now = clock.GetUtcNow().UtcDateTime;
        if (_cache.TryGetValue(id, out var cached) && cached.Version == version && now - cached.Read < CacheLife)
            return cached.Share;

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var row = await db.PublicShares.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id, cancellationToken);
        var share = row is null ? null : await ReadAsync(db, row, cancellationToken);
        if (_cache.Count >= MaxCached)
            _cache.Clear();
        _cache[id] = (version, now, share);
        return share;
    }

    /// <summary>Counts one opening of the share (written now, or with the next once a minute has passed).</summary>
    public async Task CountOpenAsync(long id, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var counter = _opens.GetOrAdd(id, _ => new OpenCounter());
        int opens;
        lock (counter)
        {
            counter.Pending++;
            if (now - counter.Written < OpenWrites)
                return;
            opens = counter.Pending;
            counter.Pending = 0;
            counter.Written = now;
        }

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await db
            .PublicShares.Where(s => s.Id == id)
            .ExecuteUpdateAsync(
                s => s.SetProperty(x => x.OpenCount, x => x.OpenCount + opens).SetProperty(x => x.LastOpened, now),
                cancellationToken
            );
    }

    /// <summary>
    /// Counts one download of the share; false (nothing counted) when its download limit is reached. The database
    /// decides, so that two guests at once never pass the limit.
    /// </summary>
    public async Task<bool> TryCountDownloadAsync(long id, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var counted = await db
            .PublicShares.Where(s => s.Id == id && (s.DownloadLimit == null || s.DownloadCount < s.DownloadLimit))
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.DownloadCount, x => x.DownloadCount + 1), cancellationToken);
        if (counted > 0 && _cache.TryGetValue(id, out var cached) && cached.Share is { } share)
            _cache[id] = cached with { Share = share with { DownloadCount = share.DownloadCount + 1 } };
        return counted > 0;
    }

    /// <summary>
    /// The bytes and files guests sent through the drop link <paramref name="id"/> so far, read from the database (not
    /// the cached copy), for its total.
    /// </summary>
    public async Task<(long Bytes, int Files)> DroppedAsync(long id, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var row = await db
            .PublicShares.AsNoTracking()
            .Where(s => s.Id == id)
            .Select(s => new { s.DroppedBytes, s.DroppedFiles })
            .FirstOrDefaultAsync(cancellationToken);
        return (row?.DroppedBytes ?? 0, row?.DroppedFiles ?? 0);
    }

    /// <summary>Counts a file of <paramref name="bytes"/> that a guest sent through the drop link.</summary>
    public async Task CountDropAsync(long id, long bytes, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await db
            .PublicShares.Where(s => s.Id == id)
            .ExecuteUpdateAsync(
                s =>
                    s.SetProperty(x => x.DroppedBytes, x => (x.DroppedBytes ?? 0) + bytes)
                        .SetProperty(x => x.DroppedFiles, x => (x.DroppedFiles ?? 0) + 1)
                        .SetProperty(x => x.LastDropped, now),
                cancellationToken
            );
    }

    private static async Task<GuestShare> ReadAsync(
        AccessDbContext db,
        PublicShare row,
        CancellationToken cancellationToken
    )
    {
        var items =
            row.Kind == PublicShareKind.Items
                ? await db
                    .PublicShareItems.AsNoTracking()
                    .Where(i => i.ShareId == row.Id)
                    .OrderBy(i => i.Position)
                    .Select(i => new GuestShareItem(i.Position, i.Path))
                    .ToListAsync(cancellationToken)
                : [];
        return new GuestShare
        {
            Id = row.Id,
            TenantId = row.TenantId,
            UserId = row.UserId,
            Kind = row.Kind,
            Path = row.Path,
            CollectionId = row.CollectionId,
            Label = row.Label,
            Lookup = row.Lookup,
            PasswordHash = row.PasswordHash,
            PassStamp = row.PassStamp,
            AllowDownload = row.AllowDownload,
            ShowSubfolders = row.ShowSubfolders,
            DownloadLimit = row.DownloadLimit,
            DownloadCount = row.DownloadCount,
            DropLimit = row.DropLimit,
            DropFileLimit = row.DropFileLimit,
            Expires = row.Expires,
            Ended = row.Ended,
            Items = items,
        };
    }
}

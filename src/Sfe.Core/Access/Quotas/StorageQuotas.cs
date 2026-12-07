using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Files.Quotas;

namespace Otools.Net.Sfe.Core.Access.Quotas;

/// <summary>
/// The storage limits of the accounts' home folders, for the whole server (agents/docs/features/quotas.md). Use is
/// counted per home folder from the space's index (by <see cref="SpaceQuotas.CountAsync"/>, the Api's worker), kept
/// in the accounts' database, and moved between counts by what SFE writes; a folder that SFE changes makes the home
/// folders it touches due for a count. Nothing here is proportional to a folder: the accounts of a space are held in
/// memory, read again when accounts change.
/// </summary>
public sealed class StorageQuotas(
    IDbContextFactory<AccessDbContext> dbFactory,
    AccessChanges changes,
    QuotaTimings timings,
    TimeProvider clock
) : IQuotaBook
{
    private readonly ConcurrentDictionary<int, QuotaLedger> _ledgers = new();
    private readonly SemaphoreSlim _reading = new(1, 1);

    /// <summary>When home folders that changed are counted again.</summary>
    public QuotaTimings Timings => timings;

    /// <inheritdoc/>
    public async ValueTask<IReadOnlyList<QuotaRoom>> LimitsAtAsync(
        int tenantId,
        string path,
        CancellationToken cancellationToken
    ) => (await LedgerAsync(tenantId, cancellationToken)).LimitsAt(path);

    /// <inheritdoc/>
    public void Wrote(int tenantId, string path, long bytes)
    {
        if (_ledgers.TryGetValue(tenantId, out var ledger))
            ledger.Wrote(path, bytes);
    }

    /// <inheritdoc/>
    public void Changed(int tenantId, string folder)
    {
        if (_ledgers.TryGetValue(tenantId, out var ledger))
            ledger.Changed(folder, clock.GetUtcNow());
    }

    /// <summary>
    /// The home folders of the space at or below <paramref name="folder"/>, or above it, counted soon.
    /// </summary>
    public void Scanned(int tenantId, string folder)
    {
        if (_ledgers.TryGetValue(tenantId, out var ledger))
            ledger.CountAll(folder, clock.GetUtcNow());
    }

    /// <summary>The home folders of the space whose count is due now.</summary>
    public async Task<List<QuotaCount>> DueAsync(int tenantId, CancellationToken cancellationToken) =>
        (await LedgerAsync(tenantId, cancellationToken)).Due(clock.GetUtcNow(), timings);

    /// <summary>A count is in: kept in memory and in the accounts' database.</summary>
    public async Task CountedAsync(int tenantId, QuotaCount count, long bytes, CancellationToken cancellationToken)
    {
        var at = clock.GetUtcNow().UtcDateTime;
        (await LedgerAsync(tenantId, cancellationToken)).Counted(count, bytes, at);
        await ChangeRowAsync(
            tenantId,
            count.UserId,
            row =>
            {
                row.UsedBytes = bytes;
                row.CountedPath = count.Home;
                row.CountedAt = at;
            },
            cancellationToken
        );
    }

    /// <summary>The space's accounts with their home folders, use and limits.</summary>
    public async Task<List<QuotaView>> ListAsync(int tenantId, CancellationToken cancellationToken) =>
        (await LedgerAsync(tenantId, cancellationToken)).Views();

    /// <summary>One account's storage in the space; null when it isn't one of the space's accounts.</summary>
    public async Task<QuotaView?> OfAsync(int tenantId, int userId, CancellationToken cancellationToken) =>
        (await ListAsync(tenantId, cancellationToken)).FirstOrDefault(v => v.UserId == userId);

    /// <summary>The space's default limit in megabytes (null or 0 = none).</summary>
    public async Task<long?> DefaultAsync(int tenantId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db
            .Tenants.Where(t => t.Id == tenantId)
            .Select(t => t.DefaultQuotaMegabytes)
            .FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>Sets the space's default limit (null or 0 = none); false when there is no such space.</summary>
    public async Task<bool> SetDefaultAsync(int tenantId, long? megabytes, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var changed = await db
            .Tenants.Where(t => t.Id == tenantId)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.DefaultQuotaMegabytes, megabytes), cancellationToken);
        HomesChanged(tenantId);
        return changed > 0;
    }

    /// <summary>Sets an account's own limit in the space (null follows the default, 0 is none).</summary>
    public async Task SetLimitAsync(int tenantId, int userId, long? megabytes, CancellationToken cancellationToken)
    {
        await ChangeRowAsync(tenantId, userId, row => row.LimitMegabytes = megabytes, cancellationToken);
        HomesChanged(tenantId);
    }

    /// <summary>
    /// Every home folder of the space counted again from the index (an administrator asks, after changes made
    /// outside SFE): marked in the database first, so that a restart goes on with those not counted yet.
    /// </summary>
    public async Task CountAgainAsync(int tenantId, CancellationToken cancellationToken)
    {
        await using (var db = await dbFactory.CreateDbContextAsync(cancellationToken))
        {
            await db
                .StorageQuotas.Where(q => q.TenantId == tenantId)
                .ExecuteUpdateAsync(s => s.SetProperty(q => q.CountedAt, (DateTime?)null), cancellationToken);
        }
        HomesChanged(tenantId);
        (await LedgerAsync(tenantId, cancellationToken)).CountAll(null, clock.GetUtcNow());
    }

    /// <summary>The space's accounts, home folders or limits changed: read again before the next use.</summary>
    public void HomesChanged(int tenantId)
    {
        if (_ledgers.TryGetValue(tenantId, out var ledger))
            ledger.Invalidate();
    }

    private async Task<QuotaLedger> LedgerAsync(int tenantId, CancellationToken cancellationToken)
    {
        var ledger = _ledgers.GetOrAdd(tenantId, _ => new QuotaLedger());
        if (IsCurrent(ledger))
            return ledger;
        await _reading.WaitAsync(cancellationToken);
        try
        {
            if (IsCurrent(ledger))
                return ledger;
            var version = changes.Version;
            var countsBefore = ledger.CountsDone;
            await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
            var accounts = await QuotaHomes.LoadAsync(db, tenantId, cancellationToken);
            ledger.Load(accounts, version, countsBefore, clock.GetUtcNow());
            return ledger;
        }
        finally
        {
            _reading.Release();
        }
    }

    private bool IsCurrent(QuotaLedger ledger) =>
        ledger.Version == changes.Version && clock.GetUtcNow() - ledger.ReadAt < timings.Reload;

    /// <summary>
    /// The account's row in the space changed, made when missing (nothing when the account or space is gone). A row
    /// that a count made at the same moment is changed in a second try.
    /// </summary>
    private async Task ChangeRowAsync(
        int tenantId,
        int userId,
        Action<StorageQuota> change,
        CancellationToken cancellationToken
    )
    {
        for (var attempt = 1; ; attempt++)
        {
            await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
            if (await RowAsync(db, tenantId, userId, cancellationToken) is not { } row)
                return;
            change(row);
            try
            {
                await db.SaveChangesAsync(cancellationToken);
                return;
            }
            catch (DbUpdateException) when (attempt == 1) { }
        }
    }

    /// <summary>The account's row in the space, made when missing; null when the account or space is gone.</summary>
    private static async Task<StorageQuota?> RowAsync(
        AccessDbContext db,
        int tenantId,
        int userId,
        CancellationToken cancellationToken
    )
    {
        if (await db.StorageQuotas.FindAsync([userId, tenantId], cancellationToken) is { } row)
            return row;
        if (
            !await db.Users.AnyAsync(u => u.Id == userId, cancellationToken)
            || !await db.Tenants.AnyAsync(t => t.Id == tenantId, cancellationToken)
        )
        {
            return null;
        }
        row = new StorageQuota { UserId = userId, TenantId = tenantId };
        db.StorageQuotas.Add(row);
        return row;
    }
}

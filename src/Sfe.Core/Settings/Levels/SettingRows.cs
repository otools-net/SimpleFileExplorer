using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Settings.Levels;

/// <summary>
/// The settings of libraries and users, one row per setting (<see cref="TenantSetting"/>, <see cref="UserSetting"/>).
/// A library's rows are read while its options are built, which is synchronous: they are cached until the next
/// change of the accounts or settings.
/// </summary>
public sealed class SettingRows(
    IDbContextFactory<AccessDbContext> dbFactory,
    AccessChanges changes,
    ILogger<SettingRows> logger
)
{
    private static readonly IReadOnlyDictionary<string, StoredSetting> NoRows = new Dictionary<string, StoredSetting>();

    private readonly ConcurrentDictionary<
        int,
        (long Version, IReadOnlyDictionary<string, StoredSetting> Rows)
    > _tenants = new();
    private (long Version, int? Id)? _defaultTenant;

    // Whether the rows have been read since the start: never (the database may not exist yet), yes, or failing since.
    private int _database = (int)DatabaseState.NotReadYet;

    private enum DatabaseState
    {
        NotReadYet,
        Read,
        Failing,
    }

    /// <summary>The first library (the configuration's), whose settings apply where no library is named.</summary>
    public int? DefaultTenantId()
    {
        var version = changes.Version;
        if (_defaultTenant is { } cached && cached.Version == version)
            return cached.Id;
        return TryReadDefaultTenantId(version);
    }

    /// <summary>The first library's id read and kept for this version; null when it can't be read.</summary>
    private int? TryReadDefaultTenantId(long version)
    {
        try
        {
            using var db = dbFactory.CreateDbContext();
            var id = db.Tenants.AsNoTracking().Where(t => t.IsDefault).Select(t => (int?)t.Id).FirstOrDefault();
            _defaultTenant = (version, id);
            Readable();
            return id;
        }
        catch (Exception ex)
        {
            Unreadable(ex);
            return null;
        }
    }

    /// <summary>The library's own settings, with their locks.</summary>
    public IReadOnlyDictionary<string, StoredSetting> ForTenant(int tenantId)
    {
        var version = changes.Version;
        if (_tenants.TryGetValue(tenantId, out var cached) && cached.Version == version)
            return cached.Rows;
        return TryReadTenantRows(tenantId, version);
    }

    /// <summary>A library's rows read and kept for <paramref name="version"/>; none when they can't be read.</summary>
    private IReadOnlyDictionary<string, StoredSetting> TryReadTenantRows(int tenantId, long version)
    {
        try
        {
            using var db = dbFactory.CreateDbContext();
            var rows = db
                .TenantSettings.AsNoTracking()
                .Where(s => s.TenantId == tenantId)
                .ToList()
                .ToDictionary(s => s.Key, s => new StoredSetting(Parse(s.Value), s.Locked), StringComparer.Ordinal);
            _tenants[tenantId] = (version, rows);
            Readable();
            return rows;
        }
        catch (Exception ex)
        {
            Unreadable(ex);
            return NoRows;
        }
    }

    /// <summary>A read worked: said once when the database answers again after failing.</summary>
    private void Readable()
    {
        var before = (DatabaseState)Interlocked.Exchange(ref _database, (int)DatabaseState.Read);
        if (before == DatabaseState.Failing)
            logger.LogInformation("The settings of the libraries can be read again");
    }

    /// <summary>
    /// A read failed; the server's settings apply meanwhile. Until a read has worked (at the first start the database
    /// may not exist yet) it is only debugged; after, it is a warning, once per outage.
    /// </summary>
    private void Unreadable(Exception ex)
    {
        var before = (DatabaseState)
            Interlocked.CompareExchange(ref _database, (int)DatabaseState.Failing, (int)DatabaseState.Read);
        if (before == DatabaseState.Read)
        {
            logger.LogWarning(
                ex,
                "Cannot read the settings of the libraries: the server's settings apply until the database answers"
            );
        }
        else
        {
            logger.LogDebug(ex, "Cannot read the settings of the libraries yet");
        }
    }

    /// <summary>Replaces a library's settings; its services read their options again.</summary>
    public async Task SaveTenantAsync(
        int tenantId,
        IReadOnlyDictionary<string, StoredSetting> rows,
        CancellationToken cancellationToken = default
    )
    {
        await using (var db = await dbFactory.CreateDbContextAsync(cancellationToken))
        {
            var strategy = db.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                db.ChangeTracker.Clear();
                await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
                await db.TenantSettings.Where(s => s.TenantId == tenantId).ExecuteDeleteAsync(cancellationToken);
                db.TenantSettings.AddRange(
                    rows.Select(r => new TenantSetting
                    {
                        TenantId = tenantId,
                        Key = r.Key,
                        Value = r.Value.Value?.ToJsonString() ?? "null",
                        Locked = r.Value.Locked,
                    })
                );
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            });
        }

        changes.SettingsChanged(tenantId);
    }

    /// <summary>The user's own settings.</summary>
    public async Task<IReadOnlyDictionary<string, JsonNode?>> ForUserAsync(
        int userId,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return (
            await db.UserSettings.AsNoTracking().Where(s => s.UserId == userId).ToListAsync(cancellationToken)
        ).ToDictionary(s => s.Key, s => Parse(s.Value), StringComparer.Ordinal);
    }

    /// <summary>Replaces the user's own settings with <paramref name="rows"/>.</summary>
    public async Task SaveUserAsync(
        int userId,
        IReadOnlyDictionary<string, JsonNode?> rows,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            await db.UserSettings.Where(s => s.UserId == userId).ExecuteDeleteAsync(cancellationToken);
            db.UserSettings.AddRange(
                rows.Select(r => new UserSetting
                {
                    UserId = userId,
                    Key = r.Key,
                    Value = r.Value?.ToJsonString() ?? "null",
                })
            );
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        });
    }

    private static JsonNode? Parse(string json)
    {
        try
        {
            return JsonNode.Parse(json);
        }
        catch (System.Text.Json.JsonException)
        {
            return null;
        }
    }
}

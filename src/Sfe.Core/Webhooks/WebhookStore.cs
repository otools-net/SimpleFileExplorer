using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Settings.Levels;

namespace Otools.Net.Sfe.Core.Webhooks;

/// <summary>
/// The webhooks of each space (agents/docs/features/webhooks.md): listed, made, changed, removed, given a new secret,
/// and their last messages. The secret is kept under the server's keys (as connections' credentials) and handed out
/// only when made: never listed.
/// </summary>
public sealed class WebhookStore(
    IDbContextFactory<AccessDbContext> dbFactory,
    ICredentialProtector protector,
    SettingLayers settings,
    TimeProvider clock
)
{
    /// <summary>The most webhooks a space may have.</summary>
    public const int MaxPerSpace = 20;

    /// <summary>The messages of a webhook kept once sent or given up (those waiting are kept too).</summary>
    public const int KeptDeliveries = 50;

    /// <summary>The webhooks of the space, oldest first.</summary>
    public async Task<IReadOnlyList<WebhookInfo>> ListAsync(int tenantId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var rows = await db
            .Webhooks.AsNoTracking()
            .Where(w => w.TenantId == tenantId)
            .OrderBy(w => w.Id)
            .ToListAsync(cancellationToken);
        var names = await NamesAsync(db, rows, cancellationToken);
        return rows.Select(w => InfoOf(w, names)).ToList();
    }

    /// <summary>
    /// Makes a webhook in the space; <see cref="WebhookRefusedException"/> when the input can't be taken.
    /// </summary>
    public async Task<WebhookCreated> CreateAsync(
        int tenantId,
        int? userId,
        WebhookInput input,
        CancellationToken cancellationToken
    )
    {
        var (name, url, events) = Check(input);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (await db.Webhooks.CountAsync(w => w.TenantId == tenantId, cancellationToken) >= MaxPerSpace)
            throw new WebhookRefusedException($"A space may have {MaxPerSpace} webhooks at most.");

        var secret = WebhookSecrets.New();
        var row = new Webhook
        {
            TenantId = tenantId,
            CreatedBy = userId,
            Name = name,
            Url = url,
            Events = events,
            Enabled = input.Enabled,
            SecretProtected = protector.Protect(secret),
            Created = clock.GetUtcNow().UtcDateTime,
        };
        db.Webhooks.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        var names = await NamesAsync(db, [row], cancellationToken);
        return new WebhookCreated(InfoOf(row, names), secret);
    }

    /// <summary>
    /// Changes a webhook of the space; null when it has none of that id. Turned on again, its failures are forgotten.
    /// </summary>
    public async Task<WebhookInfo?> UpdateAsync(
        int tenantId,
        int id,
        WebhookInput input,
        CancellationToken cancellationToken
    )
    {
        var (name, url, events) = Check(input);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var row = await db.Webhooks.FirstOrDefaultAsync(w => w.Id == id && w.TenantId == tenantId, cancellationToken);
        if (row is null)
            return null;
        if (input.Enabled && !row.Enabled)
        {
            row.FailuresInARow = 0;
            row.TurnedOffByFailures = null;
        }
        (row.Name, row.Url, row.Events, row.Enabled) = (name, url, events, input.Enabled);
        await db.SaveChangesAsync(cancellationToken);
        var names = await NamesAsync(db, [row], cancellationToken);
        return InfoOf(row, names);
    }

    /// <summary>Removes a webhook of the space with its messages; false when it has none of that id.</summary>
    public async Task<bool> DeleteAsync(int tenantId, int id, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var row = await db.Webhooks.FirstOrDefaultAsync(w => w.Id == id && w.TenantId == tenantId, cancellationToken);
        if (row is null)
            return false;
        db.Webhooks.Remove(row);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    /// <summary>
    /// Gives a webhook of the space a new secret, the old one ending at once; null when it has none of that id.
    /// </summary>
    public async Task<string?> NewSecretAsync(int tenantId, int id, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var row = await db.Webhooks.FirstOrDefaultAsync(w => w.Id == id && w.TenantId == tenantId, cancellationToken);
        if (row is null)
            return null;
        var secret = WebhookSecrets.New();
        row.SecretProtected = protector.Protect(secret);
        await db.SaveChangesAsync(cancellationToken);
        return secret;
    }

    /// <summary>The last messages of a webhook of the space, newest first; null when it has none of that id.</summary>
    public async Task<IReadOnlyList<WebhookDeliveryInfo>?> DeliveriesAsync(
        int tenantId,
        int id,
        CancellationToken cancellationToken
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await db.Webhooks.AnyAsync(w => w.Id == id && w.TenantId == tenantId, cancellationToken))
            return null;
        var rows = await db
            .WebhookDeliveries.AsNoTracking()
            .Where(d => d.WebhookId == id)
            .OrderByDescending(d => d.Id)
            .Take(KeptDeliveries + WebhookOutbox.MaxWaiting)
            .ToListAsync(cancellationToken);
        return rows.Select(InfoOf).ToList();
    }

    /// <summary>The input checked: a name, the address, the events as stored.</summary>
    private (string Name, string Url, string Events) Check(WebhookInput input)
    {
        var address = WebhookAddresses.Check(input.Url, settings.ServerLevel().Connections);
        var events = WebhookEvents.Normalize(input.Events)
            ?? throw new WebhookRefusedException("Choose at least one of the events in the list.");
        var name = input.Name?.Trim() is { Length: > 0 } typed ? typed : address.IdnHost;
        if (name.Length > Webhook.MaxNameLength)
            throw new WebhookRefusedException($"The name may have {Webhook.MaxNameLength} characters at most.");
        return (name, address.OriginalString.Trim(), events);
    }

    private static async Task<Dictionary<int, string>> NamesAsync(
        AccessDbContext db,
        IReadOnlyList<Webhook> rows,
        CancellationToken cancellationToken
    )
    {
        var ids = rows.Select(w => w.CreatedBy).OfType<int>().Distinct().ToList();
        return await db
            .Users.AsNoTracking()
            .Where(u => ids.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.UserName, cancellationToken);
    }

    private static WebhookInfo InfoOf(Webhook row, Dictionary<int, string> names) =>
        new(
            row.Id,
            row.Name,
            row.Url,
            WebhookEvents.Parse(row.Events),
            row.Enabled,
            Utc(row.Created),
            row.CreatedBy is { } user ? names.GetValueOrDefault(user) : null,
            UtcOrNull(row.TurnedOffByFailures),
            UtcOrNull(row.LastAttempt),
            row.LastStatus,
            row.LastError
        );

    private static WebhookDeliveryInfo InfoOf(WebhookDelivery row) =>
        new(
            row.Id,
            row.MessageId,
            row.Event,
            row.State,
            Utc(row.Created),
            row.Attempts,
            UtcOrNull(row.NextAttempt),
            UtcOrNull(row.LastAttempt),
            row.Status,
            row.DurationMs,
            row.Error
        );

    /// <summary>A stored UTC time (read back without its kind on every database).</summary>
    internal static DateTimeOffset Utc(DateTime value) => new(DateTime.SpecifyKind(value, DateTimeKind.Utc));

    private static DateTimeOffset? UtcOrNull(DateTime? value) => value is { } time ? Utc(time) : null;
}

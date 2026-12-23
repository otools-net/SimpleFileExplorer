using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Webhooks;

/// <summary>
/// Writes the messages of a space's webhooks as rows waiting to be sent (<see cref="WebhookDispatcher"/> sends them):
/// one per webhook turned on and made for the event, its <c>data</c> made from what that webhook's account sees. A
/// webhook with <see cref="MaxWaiting"/> messages waiting gets no more until they are sent (logged): a receiver down
/// for long never fills the database.
/// </summary>
public sealed class WebhookOutbox(
    IDbContextFactory<AccessDbContext> dbFactory,
    RightsEvaluator rights,
    TimeProvider clock,
    ILogger<WebhookOutbox> logger
)
{
    /// <summary>The most messages a webhook may have waiting.</summary>
    public const int MaxWaiting = 100;

    /// <summary>Raised once messages were written: the dispatcher looks at once.</summary>
    public event Action? Queued;

    /// <summary>Writes the messages of <paramref name="news"/> for the space's webhooks made for its event.</summary>
    public async Task QueueAsync(WebhookNews news, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var hooks = (
            await db
                .Webhooks.AsNoTracking()
                .Where(w => w.TenantId == news.TenantId && w.Enabled)
                .ToListAsync(cancellationToken)
        )
            .Where(w => WebhookEvents.Parse(w.Events).Contains(news.Event))
            .ToList();
        if (hooks.Count == 0)
            return;

        var space = await SlugAsync(db, news.TenantId, cancellationToken);
        foreach (var hook in hooks)
        {
            if (await IsFullAsync(db, hook, cancellationToken))
                continue;
            var viewer = await ViewerAsync(hook, cancellationToken);
            db.WebhookDeliveries.Add(Row(hook.Id, news.Event, space, news.Data(viewer)));
        }
        await db.SaveChangesAsync(cancellationToken);
        Queued?.Invoke();
    }

    /// <summary>
    /// Writes the test message of a webhook of the space, even turned off; its id, or null when the space has no
    /// webhook of that id.
    /// </summary>
    public async Task<long?> QueueTestAsync(int tenantId, int id, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var hook = await db
            .Webhooks.AsNoTracking()
            .FirstOrDefaultAsync(w => w.Id == id && w.TenantId == tenantId, cancellationToken);
        if (hook is null)
            return null;
        var row = Row(
            hook.Id,
            WebhookEvents.Test,
            await SlugAsync(db, tenantId, cancellationToken),
            WebhookPayloads.Test()
        );
        db.WebhookDeliveries.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        Queued?.Invoke();
        return row.Id;
    }

    private WebhookDelivery Row(int webhookId, string type, string space, object data)
    {
        var now = clock.GetUtcNow();
        return new WebhookDelivery
        {
            WebhookId = webhookId,
            MessageId = NewMessageId(),
            Event = type,
            Body = WebhookPayloads.Body(type, now, space, data),
            State = WebhookDeliveryState.Waiting,
            Created = now.UtcDateTime,
            NextAttempt = now.UtcDateTime,
        };
    }

    /// <summary>What the webhook's account sees in the space now; nothing once the account is gone.</summary>
    private async Task<WebhookViewer> ViewerAsync(Webhook hook, CancellationToken cancellationToken) =>
        hook.CreatedBy is { } user
            ? new WebhookViewer(await rights.GetAsync(new AccessSubject(hook.TenantId, user), cancellationToken))
            : new WebhookViewer(null);

    private async Task<bool> IsFullAsync(AccessDbContext db, Webhook hook, CancellationToken cancellationToken)
    {
        var waiting = await db.WebhookDeliveries.CountAsync(
            d => d.WebhookId == hook.Id && d.State == WebhookDeliveryState.Waiting,
            cancellationToken
        );
        if (waiting < MaxWaiting)
            return false;
        logger.LogWarning(
            "Webhook {Name} (#{Id}) has {Count} messages waiting: new ones are dropped until they are sent",
            hook.Name,
            hook.Id,
            waiting
        );
        return true;
    }

    private static async Task<string> SlugAsync(
        AccessDbContext db,
        int tenantId,
        CancellationToken cancellationToken
    ) =>
        await db.Tenants.Where(t => t.Id == tenantId).Select(t => t.Slug).FirstOrDefaultAsync(cancellationToken)
        ?? string.Empty;

    /// <summary>
    /// A message's id: <c>msg_</c> and 26 random characters, as the Standard Webhooks examples have them.
    /// </summary>
    private static string NewMessageId() => "msg_" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(13));
}

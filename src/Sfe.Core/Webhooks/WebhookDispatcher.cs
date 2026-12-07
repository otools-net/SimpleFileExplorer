using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Settings.Levels;

namespace Otools.Net.Sfe.Core.Webhooks;

/// <summary>
/// Sends the webhooks' messages that are due (agents/docs/features/webhooks.md), run by the Api's worker: up to
/// <see cref="Parallel"/> webhooks at once, each one's messages in order. A failed attempt is tried again after the
/// waits of <see cref="WebhookTimings.Retries"/>; a webhook whose attempts failed
/// <see cref="WebhookTimings.TurnOffAfter"/> times in a row is turned off (logged as a warning for the
/// administrators). Rows live in the database: what waits at a restart is sent after it.
/// </summary>
public sealed class WebhookDispatcher(
    IDbContextFactory<AccessDbContext> dbFactory,
    WebhookSender sender,
    WebhookOutbox outbox,
    ICredentialProtector protector,
    SettingLayers settings,
    WebhookTimings timings,
    TimeProvider clock,
    ILogger<WebhookDispatcher> logger
)
{
    /// <summary>Webhooks sent to at once.</summary>
    public const int Parallel = 4;

    /// <summary>Messages taken per round.</summary>
    private const int Batch = 50;

    /// <summary>The longest wait between two looks at the table (a message queued elsewhere wakes it sooner).</summary>
    private static readonly TimeSpan LongestWait = TimeSpan.FromMinutes(1);

    /// <summary>Sends what is due until <paramref name="stoppingToken"/>, waking when messages are queued.</summary>
    public async Task RunAsync(CancellationToken stoppingToken)
    {
        using var wake = new SemaphoreSlim(0);
        void OnQueued()
        {
            if (wake.CurrentCount == 0)
                wake.Release();
        }
        outbox.Queued += OnQueued;
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                await TrySendDueAsync(stoppingToken);
                await wake.WaitAsync(await WaitAsync(stoppingToken), stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
        finally
        {
            outbox.Queued -= OnQueued;
        }
    }

    /// <summary>Sends every message due now, once each; how many were tried.</summary>
    public async Task<int> SendDueAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        List<(long Id, int WebhookId)> due;
        await using (var db = await dbFactory.CreateDbContextAsync(cancellationToken))
        {
            due = (
                await db
                    .WebhookDeliveries.AsNoTracking()
                    .Where(d => d.State == WebhookDeliveryState.Waiting && d.NextAttempt <= now)
                    .OrderBy(d => d.NextAttempt)
                    .ThenBy(d => d.Id)
                    .Select(d => new { d.Id, d.WebhookId })
                    .Take(Batch)
                    .ToListAsync(cancellationToken)
            )
                .Select(d => (d.Id, d.WebhookId))
                .ToList();
        }
        await System.Threading.Tasks.Parallel.ForEachAsync(
            due.GroupBy(d => d.WebhookId),
            new ParallelOptions { MaxDegreeOfParallelism = Parallel, CancellationToken = cancellationToken },
            async (hook, token) =>
            {
                foreach (var (id, _) in hook.OrderBy(d => d.Id))
                    await SendOneAsync(id, token);
            }
        );
        return due.Count;
    }

    private async Task TrySendDueAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (await SendDueAsync(cancellationToken) == Batch) { }
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            logger.LogError(error, "Webhooks: the messages due could not be sent");
        }
    }

    /// <summary>How long to wait before looking again: until the next message is due, a minute at most.</summary>
    private async Task<TimeSpan> WaitAsync(CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var next = await db
            .WebhookDeliveries.Where(d => d.State == WebhookDeliveryState.Waiting)
            .MinAsync(d => d.NextAttempt, cancellationToken);
        if (next is not { } due)
            return LongestWait;
        var wait = DateTime.SpecifyKind(due, DateTimeKind.Utc) - clock.GetUtcNow().UtcDateTime;
        return wait <= TimeSpan.Zero ? TimeSpan.FromMilliseconds(1)
            : wait < LongestWait ? wait
            : LongestWait;
    }

    private async Task SendOneAsync(long id, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var delivery = await db.WebhookDeliveries.FirstOrDefaultAsync(d => d.Id == id, cancellationToken);
        var hook = delivery is null
            ? null
            : await db.Webhooks.FirstOrDefaultAsync(w => w.Id == delivery.WebhookId, cancellationToken);
        if (delivery is not { State: WebhookDeliveryState.Waiting } || hook is null)
            return;

        var attempt = await AttemptAsync(hook, delivery, cancellationToken);
        if (attempt is null)
        {
            await db.SaveChangesAsync(cancellationToken);
            return;
        }
        Record(hook, delivery, attempt);
        await db.SaveChangesAsync(cancellationToken);
        if (!hook.Enabled && hook.TurnedOffByFailures is not null && attempt.Verdict != WebhookVerdict.Delivered)
            await EndWaitingAsync(db, hook, cancellationToken);
        if (delivery.State != WebhookDeliveryState.Waiting)
            await TrimAsync(db, hook.Id, cancellationToken);
    }

    /// <summary>
    /// The attempt, or null when the message can't be sent (the webhook turned off, its secret unreadable): then
    /// marked failed without calling.
    /// </summary>
    private async Task<WebhookAttempt?> AttemptAsync(
        Webhook hook,
        WebhookDelivery delivery,
        CancellationToken cancellationToken
    )
    {
        var isTest = delivery.Event == WebhookEvents.Test;
        if (!hook.Enabled && !isTest)
            return GiveUp(delivery, "The webhook is turned off.");
        if (protector.Unprotect(hook.SecretProtected) is not { } secret)
        {
            return GiveUp(
                delivery,
                "SFE can't read the secret with this server's keys. This happens when a backup is restored without "
                    + "its keys. Make a new secret."
            );
        }
        var message = new WebhookMessage(hook.Url, secret, delivery.MessageId, delivery.Body);
        return await sender.SendAsync(message, settings.ServerLevel().Connections, cancellationToken);
    }

    private static WebhookAttempt? GiveUp(WebhookDelivery delivery, string error)
    {
        delivery.State = WebhookDeliveryState.Failed;
        delivery.NextAttempt = null;
        delivery.Error = error;
        return null;
    }

    /// <summary>The attempt written on the message and its webhook; the webhook turned off when it should be.</summary>
    private void Record(Webhook hook, WebhookDelivery delivery, WebhookAttempt attempt)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        delivery.Attempts++;
        (delivery.LastAttempt, delivery.Status, delivery.DurationMs, delivery.Error) = (
            now,
            attempt.Status,
            attempt.DurationMs,
            attempt.Error
        );
        (hook.LastAttempt, hook.LastStatus, hook.LastError) = (now, attempt.Status, attempt.Error);

        var retry = attempt.Verdict == WebhookVerdict.Retry && delivery.Attempts < timings.MaxAttempts;
        delivery.State =
            attempt.Verdict == WebhookVerdict.Delivered ? WebhookDeliveryState.Delivered
            : retry ? WebhookDeliveryState.Waiting
            : WebhookDeliveryState.Failed;
        delivery.NextAttempt = retry ? now + timings.Retries[delivery.Attempts - 1] : null;

        if (attempt.Verdict == WebhookVerdict.Delivered)
        {
            hook.FailuresInARow = 0;
            return;
        }
        if (delivery.Event != WebhookEvents.Test)
            hook.FailuresInARow++;
        if (attempt.Verdict == WebhookVerdict.Gone || hook.FailuresInARow >= timings.TurnOffAfter)
            TurnOff(hook, now);
    }

    private void TurnOff(Webhook hook, DateTime now)
    {
        if (!hook.Enabled)
            return;
        hook.Enabled = false;
        hook.TurnedOffByFailures = now;
        logger.LogWarning(
            "Webhook {Name} (#{Id}) of space #{Space} was turned off after {Count} failed attempts in a row: {Error} "
                + "Turn it on again on the Webhooks page once the receiver works.",
            hook.Name,
            hook.Id,
            hook.TenantId,
            hook.FailuresInARow,
            hook.LastError
        );
    }

    /// <summary>The messages a webhook turned off still had waiting are given up.</summary>
    private static Task EndWaitingAsync(AccessDbContext db, Webhook hook, CancellationToken cancellationToken) =>
        db
            .WebhookDeliveries.Where(d => d.WebhookId == hook.Id && d.State == WebhookDeliveryState.Waiting)
            .ExecuteUpdateAsync(
                set =>
                    set.SetProperty(d => d.State, WebhookDeliveryState.Failed)
                        .SetProperty(d => d.NextAttempt, (DateTime?)null)
                        .SetProperty(d => d.Error, "The webhook was turned off."),
                cancellationToken
            );

    /// <summary>Keeps the last <see cref="WebhookStore.KeptDeliveries"/> messages sent or given up.</summary>
    private static async Task TrimAsync(AccessDbContext db, int webhookId, CancellationToken cancellationToken)
    {
        var old = await db
            .WebhookDeliveries.Where(d => d.WebhookId == webhookId && d.State != WebhookDeliveryState.Waiting)
            .OrderByDescending(d => d.Id)
            .Skip(WebhookStore.KeptDeliveries)
            .Select(d => d.Id)
            .Take(500)
            .ToListAsync(cancellationToken);
        if (old.Count > 0)
            await db.WebhookDeliveries.Where(d => old.Contains(d.Id)).ExecuteDeleteAsync(cancellationToken);
    }
}

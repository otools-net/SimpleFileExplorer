using Otools.Net.Sfe.Api.Maintenance;
using Otools.Net.Sfe.Core.Webhooks;

namespace Otools.Net.Sfe.Api;

/// <summary>
/// Runs the webhooks (agents/docs/features/webhooks.md) while the server runs, once the update of the install is
/// confirmed: what the spaces told is written as messages (<see cref="WebhookTriggers"/>), and the messages due are
/// sent (<see cref="WebhookDispatcher"/>).
/// </summary>
public sealed class WebhookWorker(
    WebhookTriggers triggers,
    WebhookDispatcher dispatcher,
    MigrationCoordinator migration
) : BackgroundService
{
    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            // Nothing writes to the database before the update is confirmed.
            while (migration.IsBlocking)
                await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
            await Task.WhenAll(triggers.RunAsync(stoppingToken), dispatcher.RunAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }
}

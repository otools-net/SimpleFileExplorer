using Otools.Net.Sfe.Core.Mail;

namespace Otools.Net.Sfe.Api;

/// <summary>
/// Sends the queued e-mail one message after the other while the server runs (<see cref="MailQueue"/>).
/// </summary>
public sealed class MailWorker(MailQueue queue) : BackgroundService
{
    /// <inheritdoc/>
    protected override Task ExecuteAsync(CancellationToken stoppingToken) => queue.RunAsync(stoppingToken);
}

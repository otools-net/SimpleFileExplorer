using Otools.Net.Sfe.Core.Trickplay;

namespace Otools.Net.Sfe.Api;

/// <summary>Runs the background trickplay generation for the lifetime of the application.</summary>
public sealed class TrickplayWorker(TrickplayService trickplay) : BackgroundService
{
    /// <inheritdoc/>
    protected override Task ExecuteAsync(CancellationToken stoppingToken) => trickplay.RunAsync(stoppingToken);
}

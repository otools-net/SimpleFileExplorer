using System.Net.Sockets;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Otools.Net.Sfe.Core.Logs;

namespace Otools.Net.Sfe.Api.LocalName;

/// <summary>
/// Announces SFE's name on the local network (<c>sfe.local</c>, mDNS) when <see cref="LocalNameSettings"/> turn it
/// on: once the server listens, <see cref="LocalNameGate"/> decides, then <see cref="MdnsSession"/> runs until SFE
/// stops. Never stops the server: whatever fails is logged and shown on the installation page
/// (<see cref="LocalNameStatus"/>).
/// </summary>
public sealed class LocalNameAnnouncer(
    IConfiguration configuration,
    IServer server,
    IHostApplicationLifetime lifetime,
    LocalNameStatus status,
    MdnsNetwork network,
    ILogger<LocalNameAnnouncer> logger
) : BackgroundService
{
    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!LocalNameSettings.IsEnabled(configuration) || !await StartedAsync(stoppingToken))
            return;

        var plan = LocalNameGate.Decide(
            configuration,
            server.Features.Get<IServerAddressesFeature>()?.Addresses ?? [],
            network.Cards(),
            Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER") == "true"
        );
        status.Set(plan.State, plan.Host);
        if (plan.Host is not { } host)
        {
            logger.LogWarning(
                "{Setting} is on, but SFE doesn't announce its name on the local network: {Reason}.",
                LocalNameSettings.EnabledKey,
                LocalNameGate.Explain(plan.State)
            );
            return;
        }

        logger.LogSecurityWarning(
            "SFE announces itself on the local network as {Name} (mDNS, on {Addresses}): devices there find it at "
                + "{Origin}. Turn it off on the installation page ({Setting}).",
            host.HostName,
            string.Join(", ", host.Interfaces.Select(card => card.Address)),
            host.Origin,
            LocalNameSettings.EnabledKey
        );
        await TryAnnounceAsync(host, stoppingToken);
    }

    /// <summary>Runs the responder; a failure is logged and leaves the server running.</summary>
    private async Task TryAnnounceAsync(MdnsHost host, CancellationToken stoppingToken)
    {
        try
        {
            using var transport = network.Open(host.Interfaces);
            var session = new MdnsSession(new MdnsResponder(host), transport, status, logger, MdnsTiming.Default);
            await session.RunAsync(stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // SFE stops.
        }
        catch (SocketException ex)
        {
            status.Set(LocalNameState.Failed, host);
            logger.LogWarning(ex, "SFE cannot announce {Name}: the mDNS port (UDP 5353) can't be used", host.HostName);
        }
        catch (Exception ex)
        {
            status.Set(LocalNameState.Failed, host);
            logger.LogError(ex, "The announcement of {Name} on the local network stopped", host.HostName);
        }
    }

    /// <summary>Waits until the server listens (its addresses are known then); false when SFE stops first.</summary>
    private async Task<bool> StartedAsync(CancellationToken stoppingToken)
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var onStart = lifetime.ApplicationStarted.Register(() => started.TrySetResult());
        using var onStop = stoppingToken.Register(() => started.TrySetCanceled(stoppingToken));
        try
        {
            await started.Task;
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }
}

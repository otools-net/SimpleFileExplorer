using Otools.Net.Sfe.Api.Tenancy;
using Otools.Net.Sfe.Core.Connections.Indexing;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Thumbnails;
using Otools.Net.Sfe.Core.Trickplay;

namespace Otools.Net.Sfe.Api.Monitoring;

/// <summary>
/// The work waiting in each started space, read from what its services already count in memory (no database, no
/// disk): the scan, thumbnails, trickplay frames and connection syncs. Labelled by the space's id; the
/// <c>sfe_space_info</c> series gives its name.
/// </summary>
public static class SpaceMetrics
{
    private sealed record Reading(string Metric, string Help, Func<IServiceProvider, double?> Read);

    private static readonly Reading[] Readings =
    [
        new("sfe_scan_running", "1 while a scan of the space runs", ScanRunning),
        new("sfe_scan_folders_waiting", "Folders that the running scan found and has not scanned yet", FoldersWaiting),
        new("sfe_thumbnails_rendering", "Thumbnails being made now", s => Thumbnails(s)?.Activity.Rendering),
        new("sfe_thumbnails_waiting", "Thumbnails asked for and waiting for their turn", ThumbnailsWaiting),
        new("sfe_trickplay_videos_rendering", "Videos whose trickplay frames are being made now", TrickplayRendering),
        new("sfe_trickplay_videos_waiting", "Videos waiting for their trickplay frames", TrickplayWaiting),
        new("sfe_connection_syncs_running", "Connections whose index is being synced now", SyncsRunning),
    ];

    /// <summary>Writes the space info and every reading of the started spaces.</summary>
    public static void Write(PrometheusText text, IReadOnlyCollection<TenantHost> spaces)
    {
        text.Metric("sfe_space_info", "gauge", "The started spaces: their id and name");
        foreach (var space in spaces)
            text.Sample("sfe_space_info", 1, ("space", Id(space)), ("name", space.Tenant.Name));
        foreach (var reading in Readings)
        {
            text.Metric(reading.Metric, "gauge", reading.Help);
            foreach (var space in spaces)
            {
                if (ReadOf(reading, space) is { } value)
                    text.Sample(reading.Metric, value, ("space", Id(space)));
            }
        }
    }

    /// <summary>The reading; null when the space has no such service, or stopped meanwhile.</summary>
    private static double? ReadOf(Reading reading, TenantHost space)
    {
        try
        {
            return reading.Read(space.Services);
        }
        catch (ObjectDisposedException)
        {
            return null;
        }
    }

    private static string Id(TenantHost space) =>
        space.Tenant.Id.ToString(System.Globalization.CultureInfo.InvariantCulture);

    private static double? ScanRunning(IServiceProvider services) =>
        Scan(services) is { } scan ? (scan.Status.State == ScanState.Running ? 1 : 0) : null;

    private static double? FoldersWaiting(IServiceProvider services) =>
        Scan(services)?.Status is { } status
            ? (status.State == ScanState.Running ? status.DirectoriesQueued : 0)
            : null;

    private static double? ThumbnailsWaiting(IServiceProvider services) => Thumbnails(services)?.Activity.Waiting;

    private static double? TrickplayRendering(IServiceProvider services) => Trickplay(services)?.Status.Current.Count;

    private static double? TrickplayWaiting(IServiceProvider services) =>
        Trickplay(services)?.Status is { } status ? status.Queued + status.Pending : null;

    private static double? SyncsRunning(IServiceProvider services) =>
        services.GetService<ConnectionIndexes>()?.Running.Count;

    private static ScanCoordinator? Scan(IServiceProvider services) => services.GetService<ScanCoordinator>();

    private static ThumbnailService? Thumbnails(IServiceProvider services) => services.GetService<ThumbnailService>();

    private static TrickplayService? Trickplay(IServiceProvider services) => services.GetService<TrickplayService>();
}
